using System.Collections.Immutable;
using DSTVER.Core.Domain;
using DSTVER.Core.Parsing;

namespace DSTVER.Core.Semantics
{
    /// <summary>
    /// Deterministically groups normalized BO rows. Only proven coaxial two-row shoulder/core
    /// sequences are combined; near-coaxial, duplicate, and contradictory sequences block.
    /// </summary>
    public static class CompoundHoleGrouper
    {
        public static CompoundHoleGroupingResult Group(
            IEnumerable<BoHoleCandidate> candidates,
            DstvParserOptions options)
        {
            ArgumentNullException.ThrowIfNull(candidates);
            ArgumentNullException.ThrowIfNull(options);
            options.Validate();

            BoHoleCandidate[] ordered = candidates
                .OrderBy(candidate => candidate.Face)
                .ThenBy(candidate => candidate.SourceRow.LineNumber)
                .ToArray();
            var features = ImmutableArray.CreateBuilder<HoleFeature>();
            var diagnostics = ImmutableArray.CreateBuilder<Diagnostic>();
            var blocked = new HashSet<int>();

            for (int left = 0; left < ordered.Length; left++)
            {
                for (int right = left + 1; right < ordered.Length; right++)
                {
                    if (ordered[left].Face != ordered[right].Face)
                    {
                        continue;
                    }

                    double distance = CenterDistance(ordered[left], ordered[right]);
                    if (distance > options.CompoundCenterToleranceMm &&
                        distance <= options.NearlyCoaxialToleranceMm)
                    {
                        blocked.Add(left);
                        blocked.Add(right);
                        diagnostics.Add(CreatePairDiagnostic(
                            "DSTV-BO-AMBIGUOUS-NEARLY-COAXIAL",
                            ordered[left],
                            ordered[right],
                            $"BO centers differ by {distance:R} mm, which is outside the grouping tolerance " +
                            $"({options.CompoundCenterToleranceMm:R} mm) but inside the ambiguity band " +
                            $"({options.NearlyCoaxialToleranceMm:R} mm)."));
                    }
                }
            }

            var visited = new HashSet<int>();
            for (int index = 0; index < ordered.Length; index++)
            {
                if (visited.Contains(index))
                {
                    continue;
                }

                if (blocked.Contains(index))
                {
                    visited.Add(index);
                    continue;
                }

                List<int> cluster = FindCluster(index, ordered, blocked, options.CompoundCenterToleranceMm);
                foreach (int member in cluster)
                {
                    visited.Add(member);
                }

                BoHoleCandidate[] group = cluster.Select(member => ordered[member]).ToArray();
                if (group.Length == 1)
                {
                    AddSingle(group[0], features, diagnostics, options.DimensionToleranceMm);
                }
                else if (group.Length == 2)
                {
                    AddPair(group[0], group[1], features, diagnostics, options.DimensionToleranceMm);
                }
                else
                {
                    diagnostics.Add(CreateClusterDiagnostic(
                        "DSTV-BO-AMBIGUOUS-COMPOUND",
                        group,
                        $"{group.Length} coaxial BO rows form a sequence that is not yet provably compatible."));
                }
            }

            return new CompoundHoleGroupingResult(features.ToImmutable(), diagnostics.ToImmutable());
        }

        private static List<int> FindCluster(
            int seed,
            IReadOnlyList<BoHoleCandidate> candidates,
            ISet<int> blocked,
            double toleranceMm)
        {
            var cluster = new List<int>();
            var pending = new Stack<int>();
            var discovered = new HashSet<int> { seed };
            pending.Push(seed);

            while (pending.Count > 0)
            {
                int current = pending.Pop();
                cluster.Add(current);
                for (int candidate = 0; candidate < candidates.Count; candidate++)
                {
                    if (blocked.Contains(candidate) ||
                        discovered.Contains(candidate) ||
                        candidates[current].Face != candidates[candidate].Face ||
                        CenterDistance(candidates[current], candidates[candidate]) > toleranceMm)
                    {
                        continue;
                    }

                    discovered.Add(candidate);
                    pending.Push(candidate);
                }
            }

            cluster.Sort();
            return cluster;
        }

        private static void AddSingle(
            BoHoleCandidate candidate,
            ImmutableArray<HoleFeature>.Builder features,
            ImmutableArray<Diagnostic>.Builder diagnostics,
            double dimensionToleranceMm)
        {
            ImmutableArray<SourceSpan> spans = [candidate.SourceRow.Span];
            if (candidate.FabricationCode?.Equals("l", StringComparison.OrdinalIgnoreCase) == true)
            {
                if (candidate.SlotLengthMm is not > 0 ||
                    candidate.SlotWidthMm is not > 0 ||
                    candidate.AngleDegrees is null ||
                    candidate.SlotLengthMm + dimensionToleranceMm < candidate.SlotWidthMm)
                {
                    diagnostics.Add(CreateCandidateDiagnostic(
                        "DSTV-BO-SLOT-INVALID",
                        candidate,
                        "The slot row does not provide a positive major dimension, minor dimension, and angle."));
                    return;
                }

                double? endDepth = candidate.DepthMm > dimensionToleranceMm ? candidate.DepthMm : null;
                HoleBottomCondition bottom = endDepth.HasValue
                    ? HoleBottomCondition.Unresolved
                    : HoleBottomCondition.ThroughExit;
                ImmutableArray<HoleStage> stages =
                [
                    new SlotHoleStage(
                        0,
                        endDepth,
                        candidate.SlotLengthMm.Value,
                        candidate.SlotWidthMm.Value,
                        candidate.AngleDegrees.Value,
                        bottom)
                ];
                features.Add(new SlotHoleFeature(
                    candidate.FeatureId,
                    candidate.Face,
                    candidate.Center,
                    spans,
                    candidate.SlotLengthMm.Value,
                    candidate.SlotWidthMm.Value,
                    candidate.AngleDegrees.Value,
                    endDepth,
                    stages));

                if (endDepth.HasValue)
                {
                    diagnostics.Add(CreateCandidateDiagnostic(
                        "DSTV-BO-BLIND-BOTTOM-NOT-YET-IMPLEMENTED",
                        candidate,
                        "The blind-slot bottom condition is not normatively resolved."));
                }

                return;
            }

            if (candidate.FabricationCode is not null)
            {
                diagnostics.Add(CreateCandidateDiagnostic(
                    "DSTV-BO-COMPOUND-COMPANION-MISSING",
                    candidate,
                    $"Fabrication code '{candidate.FabricationCode}' requires a compatible coaxial companion row."));
                return;
            }

            if (candidate.DepthMm < -dimensionToleranceMm)
            {
                diagnostics.Add(CreateCandidateDiagnostic(
                    "DSTV-BO-NEGATIVE-DEPTH",
                    candidate,
                    "A negative hole depth cannot be normalized safely."));
                return;
            }

            if (candidate.DepthMm <= dimensionToleranceMm)
            {
                ImmutableArray<HoleStage> stages =
                [
                    new CylindricalHoleStage(
                        0,
                        null,
                        candidate.DiameterMm / 2.0,
                        HoleBottomCondition.ThroughExit)
                ];
                features.Add(new ThroughHoleFeature(
                    candidate.FeatureId,
                    candidate.Face,
                    candidate.Center,
                    spans,
                    candidate.DiameterMm,
                    stages));
                return;
            }

            ImmutableArray<HoleStage> blindStages =
            [
                new CylindricalHoleStage(
                    0,
                    candidate.DepthMm,
                    candidate.DiameterMm / 2.0,
                    HoleBottomCondition.Unresolved)
            ];
            features.Add(new BlindHoleFeature(
                candidate.FeatureId,
                candidate.Face,
                candidate.Center,
                spans,
                candidate.DiameterMm,
                candidate.DepthMm,
                HoleBottomCondition.Unresolved,
                blindStages));
            diagnostics.Add(CreateCandidateDiagnostic(
                "DSTV-BO-BLIND-BOTTOM-NOT-YET-IMPLEMENTED",
                candidate,
                "The blind-hole bottom condition is not normatively resolved."));
        }

        private static void AddPair(
            BoHoleCandidate first,
            BoHoleCandidate second,
            ImmutableArray<HoleFeature>.Builder features,
            ImmutableArray<Diagnostic>.Builder diagnostics,
            double dimensionToleranceMm)
        {
            BoHoleCandidate outer = first.DiameterMm >= second.DiameterMm ? first : second;
            BoHoleCandidate core = ReferenceEquals(outer, first) ? second : first;
            if (Math.Abs(outer.DiameterMm - core.DiameterMm) <= dimensionToleranceMm)
            {
                diagnostics.Add(CreatePairDiagnostic(
                    "DSTV-BO-AMBIGUOUS-DUPLICATE",
                    first,
                    second,
                    "Coaxial BO rows have indistinguishable diameters and cannot define ordered stages."));
                return;
            }

            if (!string.Equals(outer.FabricationCode, "s", StringComparison.OrdinalIgnoreCase) ||
                core.FabricationCode is not null ||
                outer.DepthMm <= dimensionToleranceMm ||
                core.DepthMm < -dimensionToleranceMm ||
                (core.DepthMm > dimensionToleranceMm &&
                 core.DepthMm <= outer.DepthMm + dimensionToleranceMm))
            {
                diagnostics.Add(CreatePairDiagnostic(
                    "DSTV-BO-AMBIGUOUS-COMPOUND",
                    first,
                    second,
                    "The coaxial BO rows do not prove a compatible shoulder/core depth and radius sequence."));
                return;
            }

            if (outer.AngleDegrees is double angle && (angle < 0 || angle >= 180))
            {
                diagnostics.Add(CreatePairDiagnostic(
                    "DSTV-BO-INVALID-COMPOUND-ANGLE",
                    first,
                    second,
                    $"Compound included angle {angle:R} degrees is outside the supported [0, 180) range."));
                return;
            }

            double? coreEndDepth = core.DepthMm > dimensionToleranceMm ? core.DepthMm : null;
            HoleBottomCondition coreBottom = coreEndDepth.HasValue
                ? HoleBottomCondition.Unresolved
                : HoleBottomCondition.ThroughExit;
            var spans = ImmutableArray.Create(first.SourceRow.Span, second.SourceRow.Span);
            string featureId = $"BO-L{Math.Min(first.SourceRow.LineNumber, second.SourceRow.LineNumber)}-" +
                               $"L{Math.Max(first.SourceRow.LineNumber, second.SourceRow.LineNumber)}";

            if (outer.AngleDegrees is > 0)
            {
                ImmutableArray<HoleStage> stages =
                [
                    new ConicalHoleStage(
                        0,
                        outer.DepthMm,
                        outer.DiameterMm / 2.0,
                        core.DiameterMm / 2.0),
                    new CylindricalHoleStage(
                        outer.DepthMm,
                        coreEndDepth,
                        core.DiameterMm / 2.0,
                        coreBottom)
                ];
                features.Add(new CountersinkHoleFeature(
                    featureId,
                    first.Face,
                    first.Center,
                    spans,
                    outer.DiameterMm,
                    core.DiameterMm,
                    outer.DepthMm,
                    outer.AngleDegrees.Value,
                    stages));
            }
            else
            {
                ImmutableArray<HoleStage> stages =
                [
                    new CylindricalHoleStage(
                        0,
                        outer.DepthMm,
                        outer.DiameterMm / 2.0,
                        HoleBottomCondition.Flat),
                    new CylindricalHoleStage(
                        outer.DepthMm,
                        coreEndDepth,
                        core.DiameterMm / 2.0,
                        coreBottom)
                ];
                features.Add(new CounterboreHoleFeature(
                    featureId,
                    first.Face,
                    first.Center,
                    spans,
                    outer.DiameterMm,
                    core.DiameterMm,
                    outer.DepthMm,
                    stages));
            }

            if (coreEndDepth.HasValue)
            {
                diagnostics.Add(CreatePairDiagnostic(
                    "DSTV-BO-BLIND-BOTTOM-NOT-YET-IMPLEMENTED",
                    first,
                    second,
                    "The compound hole has a blind core with an unresolved bottom condition."));
            }
        }

        private static double CenterDistance(BoHoleCandidate left, BoHoleCandidate right)
        {
            double deltaU = left.Center.U - right.Center.U;
            double deltaV = left.Center.V - right.Center.V;
            return Math.Sqrt(deltaU * deltaU + deltaV * deltaV);
        }

        private static Diagnostic CreateCandidateDiagnostic(
            string code,
            BoHoleCandidate candidate,
            string message)
        {
            return new Diagnostic(
                code,
                DiagnosticSeverity.BlockingError,
                DiagnosticStage.SemanticNormalization,
                message,
                "The operation is not eligible for certified geometry or export.",
                "Correct the source operation or implement and certify its normative semantic mapping.",
                candidate.SourceRow.Span,
                candidate.FeatureId,
                candidate.SourceRow.RawText);
        }

        private static Diagnostic CreatePairDiagnostic(
            string code,
            BoHoleCandidate first,
            BoHoleCandidate second,
            string message)
        {
            return new Diagnostic(
                code,
                DiagnosticSeverity.BlockingError,
                DiagnosticStage.SemanticNormalization,
                message,
                "Neither operation is grouped or eligible for certified geometry/export.",
                "Correct the BO centers/stages or provide an unambiguous producer definition.",
                CombinedSpan([first, second]),
                $"{first.FeatureId}+{second.FeatureId}",
                $"{first.SourceRow.RawText} | {second.SourceRow.RawText}");
        }

        private static Diagnostic CreateClusterDiagnostic(
            string code,
            IReadOnlyCollection<BoHoleCandidate> candidates,
            string message)
        {
            return new Diagnostic(
                code,
                DiagnosticSeverity.BlockingError,
                DiagnosticStage.SemanticNormalization,
                message,
                "The candidate sequence is not grouped or eligible for certified geometry/export.",
                "Reduce the sequence to a documented compatible stage chain or correct duplicate rows.",
                CombinedSpan(candidates),
                string.Join("+", candidates.Select(candidate => candidate.FeatureId)),
                string.Join(" | ", candidates.Select(candidate => candidate.SourceRow.RawText)));
        }

        private static SourceSpan CombinedSpan(IEnumerable<BoHoleCandidate> candidates)
        {
            BoHoleCandidate[] rows = candidates.OrderBy(candidate => candidate.SourceRow.LineNumber).ToArray();
            DstvSourceRow first = rows[0].SourceRow;
            DstvSourceRow last = rows[^1].SourceRow;
            return new SourceSpan(first.LineNumber, 1, last.LineNumber, last.RawText.Length + 1);
        }
    }
}
