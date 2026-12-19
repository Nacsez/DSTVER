(function () {
    "use strict";

    // Keep this compact index aligned with the nine installed article pages. The
    // regression suite verifies that every article is indexed and every target exists.
    var articles = [
        {
            href: "index.html",
            title: "Help Home",
            summary: "Open a file, select a part and find its first feature.",
            keywords: "home overview workflow workspace parts left panel toggle pane arrow viewport inspector help what is dstver first part group select"
        },
        {
            href: "getting-started.html",
            title: "Getting Started",
            summary: "Open NC1 files, understand each processing state, navigate Workspace Parts, and manage several loaded parts.",
            keywords: "open import nc nc1 dstv txt drag drop duplicate remove delete part from workspace workspace parts project explorer left panel toggle hide reveal up down clear clear all confirmation source stays disk immediate refresh pre-render prerender footer not processed processing processed processing error grey square yellow circle green orange warning triangle blocker view blockers ctrl shift group multi select reload file reprocess processing slow"
        },
        {
            href: "viewer-and-inspector.html",
            title: "Viewer and Inspector",
            summary: "Highlight a source line, frame a feature, rotate the part and change surface modes.",
            keywords: "camera mouse right click context menu remove workspace faces jump jumpy snap top bottom left right front back reset view orbit rotate model turn part pan zoom smooth smoothing drift inertia dpi overlay contour x-ray hidden line rear line visible line pink magenta green blue yellow muted shading hole wall cut bevel countersink depth clip wireframe hud nearest face unclipped render mode source header dstv inspector right panel toggle orientation widget size 1 2 3 4 5 directional arrows x y z six axis face indicator classic cube source line highlighting highlight a hole frame feature include highlighted feature in picture clear far side incoming segment bore hole missing false ring uncut internal opening text backwards status footer progress working percent cropped button caption hover pressed disabled"
        },
        {
            href: "parts-list.html",
            title: "Parts List",
            summary: "Use the independent Parts List window to scan default or aliased folders, filter and sort columns, and import selected parts while continuing to work in the main window.",
            keywords: "parts library folder alias shortcut use alias checkbox dropdown plus add minus remove delete confirmation yes no default path refresh loading progress bar large folder filter columns sort best fit selection click drag multiple rows import independent taskbar minimize maximize bring front settings priority"
        },
        {
            href: "dstv-content-support.html",
            title: "DSTV block guide",
            summary: "Read face letters and numbered planes, trace AK and IK contours and identify holes, cuts and marking paths.",
            keywords: "dstv nc1 header contour hole marking capability diagnostic support processing error bo ak ik sc physical overlay source inspection trace radius arc signed miter mitre slot surface face behind flange cut plane e1 b1 i1 a1 pu si ko pr tube hole bore angle bend camber"
        },
        {
            href: "settings-and-workspace.html",
            title: "Settings and Workspace",
            summary: "Change text size, spacing, theme, viewport background, icons, folders, editable export names, input options, pre-rendering, viewport legend, and saved workspace layout.",
            keywords: "settings options scroll wheel dropdown custom editable prefix suffix system light dark theme accent viewport background black white gray grey blue legend hud icon info information icons size none small large too big font density compact comfortable paths export tab path folder stl step stp screenshot png jpeg jpg bmp default file type dropdown filename naming mask header order drawing piece profile length date time beta suffix orientation widget directional arrows x y z face indicator workspace side panel visibility l r hide reveal width prerender"
        },
        {
            href: "exporting.html",
            title: "Exporting",
            summary: "Save a screenshot, export a single model or a batch, and check the result.",
            keywords: "export cannot export disabled unavailable stl step stp screenshot save image png jpeg jpg bmp default file type dropdown viewport dimensions filename naming mask header order drawing piece profile length date time validated beta faceted beta suffix manifold faceted brep closed shell preflight report batch group folder non colliding skipped blocked details receipt preview omitted include highlighted feature in picture"
        },
        {
            href: "commands-and-shortcuts.html",
            title: "Commands and Shortcuts",
            summary: "Command bar actions, command palette search, availability rules, and keyboard shortcuts.",
            keywords: "command shortcut keyboard ribbon bar palette ctrl shift group context menu view blockers faces caret down arrow f1 f12 overlay reprocess export batch"
        },
        {
            href: "troubleshooting.html",
            title: "Troubleshooting",
            summary: "Investigate import, processing, display, export, Parts List, settings, layout, and OpenGL driver problems by symptom.",
            keywords: "troubleshoot error empty disabled unavailable cannot export driver opengl log layout off screen blank screen parse geometry processing slow hole missing text backwards reload file reprocess"
        }
    ];

    // Ignore common question words so natural queries such as "why is processing
    // slow" still match the task terms in this compact offline index.
    var ignoredWords = {
        "a": true,
        "an": true,
        "and": true,
        "do": true,
        "for": true,
        "how": true,
        "i": true,
        "is": true,
        "my": true,
        "of": true,
        "the": true,
        "to": true,
        "what": true,
        "why": true
    };

    function readQuery() {
        var queryString = window.location.search || "";
        var match = /(?:^|[?&])q=([^&]*)/i.exec(queryString);
        if (!match) {
            return "";
        }

        try {
            return decodeURIComponent(match[1].replace(/\+/g, " "));
        } catch (error) {
            return match[1].replace(/\+/g, " ");
        }
    }

    function normalizedWords(value) {
        var normalized = (value || "").toLowerCase().replace(/^\s+|\s+$/g, "");
        var candidates = normalized ? normalized.split(/\s+/) : [];
        var words = [];
        for (var index = 0; index < candidates.length; index += 1) {
            if (!ignoredWords[candidates[index]]) {
                words.push(candidates[index]);
            }
        }

        return words;
    }

    function matches(article, words) {
        var haystack = (article.title + " " + article.summary + " " + article.keywords).toLowerCase();
        for (var index = 0; index < words.length; index += 1) {
            if (haystack.indexOf(words[index]) < 0) {
                return false;
            }
        }

        return true;
    }

    function appendResult(host, article) {
        var result = document.createElement("div");
        result.className = "kb-search-result";

        var heading = document.createElement("h3");
        var link = document.createElement("a");
        link.href = article.href;
        link.appendChild(document.createTextNode(article.title));
        heading.appendChild(link);

        var summary = document.createElement("p");
        summary.appendChild(document.createTextNode(article.summary));

        result.appendChild(heading);
        result.appendChild(summary);
        host.appendChild(result);
    }

    var input = document.getElementById("kb-search-query");
    var status = document.getElementById("kb-search-status");
    var results = document.getElementById("kb-search-results");
    if (!input || !status || !results) {
        return;
    }

    var query = readQuery();
    input.value = query;
    while (results.firstChild) {
        results.removeChild(results.firstChild);
    }

    var words = normalizedWords(query);
    if (words.length === 0) {
        status.innerText = "Enter a search above to browse " + articles.length + " offline articles.";
        return;
    }

    var matched = [];
    for (var index = 0; index < articles.length; index += 1) {
        if (matches(articles[index], words)) {
            matched.push(articles[index]);
        }
    }

    status.innerText = matched.length + (matched.length === 1 ? " article" : " articles") + " found for '" + query + "'.";
    if (matched.length === 0) {
        var empty = document.createElement("p");
        empty.className = "kb-search-empty";
        empty.appendChild(document.createTextNode("No article matched every word. Try fewer words or browse the article tree."));
        results.appendChild(empty);
        return;
    }

    for (var resultIndex = 0; resultIndex < matched.length; resultIndex += 1) {
        appendResult(results, matched[resultIndex]);
    }
}());
