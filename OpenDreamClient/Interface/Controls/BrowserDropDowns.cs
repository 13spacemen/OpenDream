namespace OpenDreamClient.Interface.Controls;

/// <summary>
/// Makes drop-down lists (select elements) work in browser controls.
/// <br/>
/// CEF draws an open list apart from its page, for the program to show on top of it. RT throws that picture away, so the list
/// opened but nobody saw it. Chromium can also draw the list inside the page, as the page's own styles may ask for with
/// "appearance: base-select". This has every list do so while it's open, looking like the usual one.
/// The select stays the browser's own, so a choice runs the page's onchange as ever, and a closed one isn't touched.
/// <br/>
/// List boxes (with multiple, or a size over 1) are always drawn in the page.
/// </summary>
public static class BrowserDropDowns {
    /// <summary>
    /// Closes an open list, for when the player turns to something outside of the page
    /// </summary>
    public const string CloseScript = "window.dispatchEvent(new Event('opendream-unfocus'))";

    /// <summary>
    /// Goes at the top of every page, before the page's own scripts
    /// </summary>
    public const string PageScript = """
        <script>(function () {
            if (!CSS.supports('selector(::picker(select))')) return;

            var sheet = null, rules, opened, search = '', lastLetter = 0;

            function isDropDown(element) {
                return element instanceof HTMLSelectElement && !element.multiple && element.size < 2 && !element.matches(':disabled');
            }

            // The option or group of a drop-down list that an event comes from. A list box's are the page's own business.
            function inList(target) {
                var part = target instanceof Element && target.closest('option, optgroup');
                return part && isDropDown(part.closest('select')) ? part : null;
            }

            function show(selector) { sheet.replaceSync(rules.replace('{select}', selector)); }

            function drawInPage(select, selector) {
                if (!sheet) {
                    sheet = new CSSStyleSheet();
                    watchLists();
                }

                opened = select;
                sheet.replaceSync(''); // So that this reads how the closed select looks
                var styles = getComputedStyle(select), width = styles.width, height = styles.height;
                var hasArrow = styles.appearance !== 'none', isFilled = !/^rgba\(.*, 0\)$/.test(styles.backgroundColor);
                function keep(names, end) {
                    return names.map(function (name) { return name + ': ' + styles.getPropertyValue(name) + end; }).join(' ');
                }

                // In a layer, what the page's own styles say goes first, except for !important where the layer does
                rules = '@layer {' +
                    '{select} { appearance: base-select !important; display: inline-flex !important; min-width: 0 !important; min-height: 0 !important;' +
                        keep(['box-sizing', 'vertical-align'], ' !important;') +
                        keep(['border', 'border-radius', 'background-color', 'color', 'font', 'padding'], ';') +
                        (hasArrow ? 'padding-inline-start: calc(' + styles.paddingInlineStart + ' + 4px);' : '') +
                        'align-items: center; gap: 0; overflow: hidden; white-space: nowrap; {size} }' +
                    'select::picker-icon { content: ""; flex: none; width: 10px; height: 6px; margin: 0; margin-inline: auto 4px;' +
                        'background: currentColor; clip-path: polygon(0 20%, 13% 0, 50% 58%, 87% 0, 100% 20%, 50% 100%);' +
                        (hasArrow ? '' : 'display: none;') + ' }' +
                    'select::picker(select) { appearance: base-select !important; box-sizing: border-box; max-width: 100vw; margin: 0; padding: 0;' +
                        'border: 1px solid #767676; border-radius: 0;' + keep(['color', 'font'], ';') +
                        'background: ' + (isFilled ? styles.backgroundColor : 'Canvas') + '; }' +
                    'select hr { margin: 3px 0; }' +
                    'option { min-height: 1lh; padding: 0 4px; outline: none; white-space: nowrap; }' +
                    'optgroup option { padding-inline-start: 20px; }' +
                    'option::checkmark { display: none; }' +
                    'option:not(:focus) { background: none; }' +
                    'option:focus { background: #1967d2 !important; color: #fff !important; } }';

                var root = select.getRootNode();
                if (root.adoptedStyleSheets.indexOf(sheet) < 0)
                    root.adoptedStyleSheets.push(sheet);

                // One that the page gave no size of its own would now get another
                var allRules = rules;
                rules = allRules.replace('{size}', '');
                show(selector);
                styles = getComputedStyle(select);
                if (styles.width !== width || styles.height !== height) {
                    rules = allRules.replace('{size}', 'flex: none !important; width: ' + width + ' !important; height: ' + height + ' !important;');
                    show(selector);
                }
            }

            function open(select) {
                drawInPage(select, 'select');
                try { select.showPicker(); } catch (e) { }
                show('select:open');
            }

            function close() {
                if (!opened || !opened.matches(':open')) return;

                sheet.replaceSync('');
                opened.focus({ preventScroll: true });
            }

            function isLetter(e) {
                return e.key.length === 1 && !e.ctrlKey && !e.altKey && !e.metaKey && (e.key !== ' ' || performance.now() - lastLetter < 1000);
            }

            // The next option that starts with what was typed. The same letter again and again goes through all that start with it.
            function find(select, current, letter) {
                search = performance.now() - lastLetter < 1000 ? search + letter : letter;
                lastLetter = performance.now();

                var text = search.split(search[0]).join('') ? search : search[0];
                for (var i = text.length > 1 ? 0 : 1; i <= select.options.length; i++) {
                    var option = select.options[(current + i) % select.options.length];
                    if (!option.matches(':disabled, [hidden]') && option.label.trim().toLowerCase().startsWith(text)) return option;
                }
            }

            // A browser's own list is a window apart from the page, which hears nothing of what happens in there but the choice
            function watchLists() {
                var x, y;
                ['pointerdown', 'pointerup', 'pointermove', 'pointerover', 'pointerout', 'mousedown', 'mouseup', 'mousemove', 'mouseover', 'mouseout',
                    'click', 'dblclick', 'auxclick', 'contextmenu', 'keydown', 'keyup', 'keypress', 'focusin', 'focusout', 'focus', 'blur'
                ].forEach(function (type) {
                    window.addEventListener(type, function (e) {
                        var target = e.composedPath()[0], part = inList(target), from = e.relatedTarget;
                        if (!part && !(inList(from) && from.closest('select') === target)) return;
                        e.stopImmediatePropagation();
                        if (!part) return;

                        var select = part.closest('select');
                        if (type === 'mousemove' && (e.screenX !== x || e.screenY !== y)) { // Not when the list scrolls under the mouse
                            x = e.screenX; y = e.screenY;
                            if (part.matches('option')) part.focus({ preventScroll: true });
                        } else if (type === 'keydown' && isLetter(e)) {
                            e.preventDefault();
                            var found = find(select, part.index, e.key.toLowerCase());
                            if (found) found.focus();
                        } else if (type === 'focusout') {
                            // The list's scroll bar takes the focus from the options, and the arrow keys with it
                            setTimeout(function () {
                                if (select.matches(':open:focus')) part.focus({ preventScroll: true });
                            });
                        }
                    }, true);
                });
            }

            window.addEventListener('mousedown', function (e) {
                var select = e.composedPath()[0];
                if (e.button !== 0 || !isDropDown(select) || select.matches(':open')) return;

                drawInPage(select, 'select:open, select:active'); // The browser opens the list after this event
                setTimeout(show, 0, 'select:open');
            }, true);

            window.addEventListener('keydown', function (e) {
                var select = e.composedPath()[0];
                if (e.defaultPrevented || !isDropDown(select)) return;

                if (isLetter(e)) {
                    // RT sends typed letters only to text boxes, so the browser doesn't look for the option itself
                    e.preventDefault();
                    var found = find(select, select.selectedIndex, e.key.toLowerCase());
                    if (!found || found.selected) return;

                    found.selected = true;
                    select.dispatchEvent(new Event('input', { bubbles: true, composed: true }));
                    select.dispatchEvent(new Event('change', { bubbles: true }));
                } else if (e.key === 'Enter' || e.key === ' ' || e.key === 'F4' || (e.altKey && /^Arrow(Up|Down)$/.test(e.key))) {
                    e.preventDefault();
                    open(select);
                }
            });

            window.addEventListener('opendream-unfocus', function () {
                close();
                for (var i = 0; i < frames.length; i++)
                    try { frames[i].dispatchEvent(new Event('opendream-unfocus')); } catch (e) { } // Not for a website's frame
            });
        })();</script>
        """;
}
