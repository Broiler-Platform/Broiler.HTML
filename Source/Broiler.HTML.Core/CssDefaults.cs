namespace Broiler.HTML.Core;

internal static class CssDefaults
{
    public const string DefaultStyleSheet = @"
        html, address,
        blockquote,
        body, dd, div,
        dl, dt, fieldset, form,
        frame, frameset,
        h1, h2, h3, h4,
        h5, h6, listing,
        ol, p, ul, center,
        dir, menu, pre,
        plaintext, xmp   { display: block }
        li              { display: list-item }
        legend          { display: block }
        head            { display: none }
        table           { display: table }
        tr              { display: table-row }
        thead           { display: table-header-group }
        tbody           { display: table-row-group }
        tfoot           { display: table-footer-group }
        col             { display: table-column }
        colgroup        { display: table-column-group }
        td, th          { display: table-cell }
        caption         { display: table-caption }
        th              { font-weight: bolder; text-align: center }
        caption         { text-align: center }
        body            { margin: 8px }
        h1              { font-size: 2em; margin: .67em 0 }
        h2              { font-size: 1.5em; margin: .75em 0 }
        h3              { font-size: 1.17em; margin: .83em 0 }
        h4, p,
        blockquote, ul,
        ol, dl, dir,
        menu, listing,
        plaintext, xmp  { margin: 1em 0 }
        /* HTML §15.3.13 (The fieldset and legend elements), as Chromium has it: a 2px groove
           around the fieldset, the legend's 2px of inline padding, and no block margins on a
           fieldset or a form, which CSS 2.1's sample sheet gave both. Chromium's ThreeDFace is
           rgb(239, 239, 239). */
        fieldset        { margin: 0 2px; padding: 0.35em 0.75em 0.625em;
                          border: 2px groove rgb(239, 239, 239); }
        legend          { padding: 0 2px }
        h5              { font-size: .83em; margin: 1.5em 0 }
        h6              { font-size: .75em; margin: 1.67em 0 }
        h1, h2, h3, h4,
        h5, h6, b,
        strong          { font-weight: bolder; }
        blockquote      { margin-left: 40px; margin-right: 40px }
        i, cite, em, dfn,
        var, address    { font-style: italic }
        abbr[title],
        acronym[title]  { text-decoration: dotted underline }
        /* HTML §15.3.3 (Flow content) gives listing, plaintext and xmp pre's rendering:
           display: block, margin-block: 1em, font-family: monospace, white-space: pre.
           They join pre's display group above and p's margin group (margin-block written as
           `margin: 1em 0`, as for p, which has the same rule), and pre in the two rules below.
           The HTML Standard tokenizes xmp as RAWTEXT and plaintext as PLAINTEXT (Broiler.Dom.Html
           does so from its tokenizer update on), so their content is literal text whose line
           breaks only survive with white-space: pre. A known gap, tracked in docs/roadmap.md:
           pre's legacy `font-size: 10pt; margin-top: 15px` further down stays pre-only, so pre
           still renders smaller than listing, plaintext and xmp, with no bottom margin. */
        listing, plaintext,
        pre, xmp, tt, code,
        kbd, samp       { font-family: monospace }
        listing, plaintext,
        pre, xmp        { white-space: pre }
        /* A field and a button have a background of their own, and so a text colour of their own,
           as in Chromium. White text of the page could not be read in them. */
        button, textarea,
        input, select   { display: inline-block; border: 1px solid #767676;
                          padding: 1px 2px; background-color: #ffffff; color: black;
                          font-size: 13.3333px; font-family: Arial, sans-serif; }
        /* How large a field is goes by what is in it, and so does the rest of a select's padding (FieldContent). */
        select           { padding: 1px 0; }
        select[multiple],
        select[size]:not([size=""0""]):not([size=""1""]) { padding: 0; }
        /* HTML §15.5 (Form controls): the size of these is the one of the border box. Other fields have none of that. */
        button, select,
        input[type=""search""],
        input[type=""submit""],
        input[type=""button""],
        input[type=""reset""] { box-sizing: border-box; }
        /* Chromium's font for dates and times, whose parts have the same width in it whatever they are. */
        input[type=""date""],
        input[type=""month""],
        input[type=""week""],
        input[type=""time""],
        input[type=""datetime-local""] { font-family: monospace; }
        input[type=""hidden""] { display: none; border: none; padding: 0; }
        input[type=""checkbox""],
        input[type=""radio""] { width: 13px; height: 13px;
                          padding: 0; box-sizing: border-box; }
        /* The margins Chromium and Firefox give the two. How they look is up to FieldToggle, unless the page draws them. */
        input[type=""radio""]    { margin: 3px 3px 0 5px; }
        input[type=""checkbox""] { margin: 3px 3px 3px 4px; }
        input[type=""range""] { margin: 2px; padding: 0; border: none; }
        input[type=""color""] { width: 50px; height: 27px; box-sizing: border-box; background-color: #efefef; }
        input[type=""submit""],
        input[type=""button""],
        input[type=""reset""] { padding: 1px 6px;
                          background-color: #f0f0f0; text-align: center; }
        button           { padding: 1px 6px; background-color: #f0f0f0; text-align: center; }
        /* Chromium's disabled controls: greyed text on a faint grey field. */
        input:disabled,
        textarea:disabled { color: rgb(84, 84, 84); background-color: rgba(239, 239, 239, 0.3); }
        button:disabled,
        input[type=""submit""]:disabled,
        input[type=""button""]:disabled,
        input[type=""reset""]:disabled { color: rgba(16, 16, 16, 0.3); background-color: rgba(239, 239, 239, 0.3); }
        /* These two are no fields to type into: a button with a text beside it (FieldContent), and a picture. */
        input[type=""file""],
        input[type=""image""],
        input[type=""file""]:disabled,
        input[type=""image""]:disabled { padding: 0; border: none; background-color: transparent; }
        /* HTML §15.3.10 (Form controls): textarea { white-space: pre-wrap }. Its text content
           is the control's value, so its line breaks and indentation must show. */
        textarea         { white-space: pre-wrap; }
        /* The text of an empty field, as Chromium has it: grey on a light and on a dark page, and with all of its
           spaces. Where it is in the field is up to FieldContent. */
        ::placeholder    { color: rgb(117, 117, 117) }
        input::placeholder { white-space: pre }
        /* HTML §15.3.10 (Form controls) resets text properties of these, so they do not have those of the
           page around them. Only word-spacing and letter-spacing are here yet, and the line-height of all but a button, see
           docs/roadmap.md for the others. */
        button, textarea,
        input, select   { word-spacing: normal; letter-spacing: normal }
        textarea,
        input, select   { line-height: normal }
        big             { font-size: 1.17em }
        small, sub, sup { font-size: .83em }
        sub             { vertical-align: sub }
        sup             { vertical-align: super }
        /* HTML §15.3.8 (Tables): the width of a <table> is that of its border box, unlike that of another box
           with display: table. */
        table           { box-sizing: border-box; border-spacing: 2px; }
        thead, tbody,
        tfoot, tr       { vertical-align: middle }
        td, th          { vertical-align: inherit; padding: 1px }
        s, strike, del  { text-decoration: line-through }
        hr              { border: 1px inset; color: gray }
        ol, ul, dir,
        menu            { padding-inline-start: 40px }
        dd              { margin-inline-start: 40px }
        ol              { list-style-type: decimal }
        ul, dir, menu   { list-style-type: disc }
        ol ul, ul ol,
        ul ul, ol ol    { margin-top: 0; margin-bottom: 0 }
        ol ul, ul ul   { list-style-type: circle }
        ul ul ul, 
        ol ul ul, 
        ul ol ul        { list-style-type: square }
        u, ins          { text-decoration: underline }
        /*br:before       { content: ""\A"" }*/
        br:before       { content: """" }
        :before, :after { white-space: pre-line }
        /* This centres the blocks in it, too: tables, for example. */
        center          { text-align: -webkit-center }
        hr              { margin-left: auto; margin-right: auto }
        /* An <a> is a link only with an href. Without one it is the target of a link, or nothing yet,
           and text like any other. */
        :link, :visited { color: #0055BB; text-decoration: underline }
        :focus-visible  { outline: thin dotted invert }

        /* HTML Standard 15.3.5, Bidirectional text. The CSS 2.1 sample sheet has bidi-override and embed for these,
           which let the text around take part in the order of theirs. */
        bdi, output,
        *[DIR=""ltr""], *[DIR=""rtl""] { unicode-bidi: isolate }
        bdo, bdo[DIR]   { unicode-bidi: isolate-override }
        *[DIR=""ltr""]    { direction: ltr }
        *[DIR=""rtl""]    { direction: rtl }

        /* CSS 2.1 Appendix D's sample sheet also starts every h1 on a new page in print. No
           browser's UA sheet does, and a page whose first element is an h1 then printed a blank
           first page, so that rule is left out; the ones that only avoid a break stay. */
        @media print {
          h1, h2, h3,
          h4, h5, h6    { page-break-after: avoid }
          ul, ol, dl    { page-break-before: avoid }
        }

        /* Not in the specification but necessary */
        /* NOTE: no blanket `table`/`td`/`th` { border-color } UA rule. Such a
           rule is a *longhand* that the post-cascade `border`-shorthand expansion
           cannot override, so an author `table{border:1px solid green}` (or
           `td{...}`) kept the UA grey border-color and rendered grey instead of
           green — every author-bordered table/cell (WPT issue #1143,
           css/CSS2/tables/border-conflict-*). Browsers default a border-color on
           the *table* only; Broiler's cascade can't honour that without breaking
           the author shorthand, so the legacy `<table border>` grey is applied
           directly in LayoutTreeBuilder (TranslateAttributes / ApplyTableBorder), not
           here, and author CSS is left to win normally. */
        /* Replaced inline elements — WHATWG default rendering */
        iframe          { border: 2px inset; display: inline-block }
        object          { display: inline-block }

        /* HTML5 semantic/sectioning elements – display:block per WHATWG */
        section, article,
        nav, aside,
        header, footer,
        main, figure,
        figcaption,
        details, summary { display: block }
        /* HTML §15.3.8 (The details and summary elements), as Chromium has it: the triangle is the list marker of the first
           summary, so a page can take it away or choose another one. With :where(), a rule of the page for summary wins in
           HTML with this sheet in its header, too (HtmlGenerationStyle.InHeader). */
        :where(details) > summary:where(:first-of-type) { display: list-item; counter-increment: list-item 0; list-style: inside disclosure-closed }
        :where(details[open]) > summary:where(:first-of-type) { list-style-type: disclosure-open }

        /* HTML5 text-level elements – inline by default */
        mark            { background-color: yellow; color: black }

        /* HTML <dialog> — native UA display + box chrome (open dialogs are block boxes
           with a border, padding and white background; closed are display:none). The border is
           Chromium's `border: solid`, medium (3px) in the dialog's own text colour, and that is
           CanvasText, black, whatever colour the dialog's parent has.
           Requires the :not([open]) selector-matcher fix, and — so an author reset such
           as `dialog { border:0; background:transparent }` overrides these equal-
           specificity UA rules — the shorthand-vs-longhand origin-precedence cascade fix
           (author `background` shorthand must beat this UA `background-color` longhand). */
        dialog          { display: block; border: solid; padding: 1em; color: black; background-color: white }
        dialog:not([open]) { display: none }

        /* HTML Rendering (dialogs), as Chromium's sheet has them: an open dialog is an absolutely
           positioned box at its place in the flow, centred across and sized to its content; a modal one
           (:modal, which the scripting host stamps) is fixed and centred in the viewport too, and scrolls
           what does not fit within 6px and 2em of its edges. Without them an open dialog was a block in
           the flow, as wide as the page, and a modal one stood at the top of it. */
        dialog          { position: absolute; left: 0; right: 0; width: fit-content; height: fit-content; margin: auto }
        dialog:modal    { position: fixed; overflow: auto; top: 0; bottom: 0; max-width: calc(100% - 6px - 2em); max-height: calc(100% - 6px - 2em) }

        /* HTML Rendering (popovers): a popover that is not showing generates no box, unless it is an
           open dialog. Showing is the scripting host's state, which it stamps into the markup it hands
           the renderer (:popover-open); without the rule every closed popover was drawn in the flow. */
        [popover]:not(:popover-open):not(dialog[open]) { display: none }

        /* HTML Rendering (popovers), as Chromium's sheet has it: a popover is a fixed box centred in the
           viewport and sized to its content -- all four insets 0 with auto margins, so an author's top or
           left alone still leaves it centred in what remains -- with a border and padding of its own; and
           a dialog showing as a popover is displayed though it has no open attribute. */
        [popover]       { position: fixed; top: 0; right: 0; bottom: 0; left: 0; width: fit-content; height: fit-content; margin: auto; border: solid; padding: 0.25em; overflow: auto; color: black; background-color: white }
        dialog:popover-open { display: block }

        /* Hidden elements (HTML5) */
        template,
        [hidden]        { display: none }
        style, title,
        script, link,
        meta, area,
        base, param     { display:none }
        /* HTML §15.3.1 (Hidden elements) hides noembed and noframes everywhere, not only a
           frameset's noframes (which LayoutTreeBuilder also hides). The HTML Standard tokenizes both
           as RAWTEXT (Broiler.Dom.Html does so from its tokenizer update on), so a visible box
           would paint their fallback markup as literal text. datalist, from the same list, is
           a suggestion source, not content. basefont from that list is left out on purpose:
           Broiler.Dom.Html does not parse it as a void element, so it contains its following
           siblings and hiding it would hide them too. Broiler.CSS.Dom's
           CssUserAgentDefaults.DisplayValues leaves it out for the same reason; hide it in both
           sheets together (docs/roadmap.md). */
        datalist,
        noembed,
        noframes,
        rp              { display: none }

        /* HTML §15.3.4 (Phrasing content): an annotation is half as large as its base, and what its
           text and lines inherit from the paragraph is not for it. */
        ruby            { display: ruby; text-indent: 0 }
        rt              { display: ruby-text; text-indent: 0 }
        ruby > rt       { font-size: 50%; line-height: normal; text-align: start }
        pre             { font-size: 10pt; margin-top: 15px; }
        
        /*This is the background of the HtmlToolTip*/
        .htmltooltip {
            border:solid 1px #767676;
            background-color:white;
            background-gradient:#E4E5F0;
            padding: 8px; 
            Font: 9pt Tahoma;
        }";
}
