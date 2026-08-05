(function () {
    "use strict";

    // Keep this compact index aligned with the nine installed article pages. The
    // regression suite verifies that every article is indexed and every target exists.
    var articles = [
        {
            href: "index.html",
            title: "Help Home",
            summary: "Workspace map and common review workflows for the project explorer, viewport, inspector, commands, and exports.",
            keywords: "home overview workflow project explorer import queue viewport inspector help"
        },
        {
            href: "getting-started.html",
            title: "Getting Started",
            summary: "Open files, navigate the Project Explorer, remove parts from the workspace without deleting files, understand processing states, and use selection-independent pre-rendering.",
            keywords: "open import drag drop duplicate remove from workspace project explorer up down clear pre-render prerender footer not processed processing processed processing error"
        },
        {
            href: "viewer-and-inspector.html",
            title: "Viewer and Inspector",
            summary: "Orbit, pan, zoom, reset the view, choose the Classic cube or directional-arrows orientation widget, show the optional face indicator, and inspect render modes and overlays.",
            keywords: "camera mouse right click reset view overlay x-ray wireframe hud render mode source header dstv tab orientation widget directional arrows face indicator classic cube"
        },
        {
            href: "parts-list.html",
            title: "Parts List",
            summary: "Scan the configured parts folder, filter and sort columns, reset columns with Best Fit, drag-select row ranges, and import selected parts.",
            keywords: "parts library folder filter columns sort best fit selection click drag multiple rows import"
        },
        {
            href: "dstv-content-support.html",
            title: "DSTV Content Support",
            summary: "Supported DSTV sections, diagnostics, processing outcomes, capability levels, and operation disclosure.",
            keywords: "dstv nc1 header contour hole marking capability diagnostic support processing error"
        },
        {
            href: "settings-and-workspace.html",
            title: "Settings and Workspace",
            summary: "Theme, viewport colors, None Small and Large icon modes, orientation widget and face indicator options, independent STL and STEP export folders, interaction, pre-rendering, and layout persistence.",
            keywords: "settings system light dark theme accent viewport background black white gray blue icon size none small large font density paths export path folder stl step orientation widget directional arrows face indicator workspace prerender"
        },
        {
            href: "exporting.html",
            title: "Exporting",
            summary: "Validated STL Beta, Faceted STEP Beta, screenshots, closed-manifold eligibility, and operation disclosure reports.",
            keywords: "export stl step screenshot png jpg bmp manifold faceted brep closed shell report"
        },
        {
            href: "commands-and-shortcuts.html",
            title: "Commands and Shortcuts",
            summary: "Command bar actions, command palette search, availability rules, and keyboard shortcuts.",
            keywords: "command shortcut keyboard ribbon bar palette ctrl f1 f12 overlay reprocess"
        },
        {
            href: "troubleshooting.html",
            title: "Troubleshooting",
            summary: "Resolve import, processing, display, export, parts-list, settings, layout, and OpenGL driver problems.",
            keywords: "troubleshoot error empty disabled unavailable driver opengl log layout off screen parse geometry"
        }
    ];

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
        return normalized ? normalized.split(/\s+/) : [];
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
