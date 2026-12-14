/* ScholarTrack - small progressive enhancements. No libraries. */
(function () {
    'use strict';

    function $(sel, root) { return (root || document).querySelector(sel); }
    function $all(sel, root) { return Array.prototype.slice.call((root || document).querySelectorAll(sel)); }
    function round2(n) { return Math.round((n + Number.EPSILON) * 100) / 100; }
    function fmt2(n) { return (Math.round(n * 100) / 100).toFixed(2); }

    // Confirm dialogs: <form data-confirm="..."> or <button data-confirm="...">
    document.addEventListener('submit', function (e) {
        var msg = e.target.getAttribute && e.target.getAttribute('data-confirm');
        if (msg && !window.confirm(msg)) e.preventDefault();
    });
    document.addEventListener('click', function (e) {
        var el = e.target.closest ? e.target.closest('button[data-confirm]') : null;
        if (el && !window.confirm(el.getAttribute('data-confirm'))) e.preventDefault();
    });

    // Selects/inputs that submit their form when changed.
    $all('[data-autosubmit]').forEach(function (el) {
        el.addEventListener('change', function () {
            if (el.form) el.form.submit();
        });
    });

    // Drop zones: show chosen file name and support drag and drop.
    $all('.dropzone').forEach(function (zone) {
        var input = $('input[type=file]', zone);
        var label = $('.dz-name', zone);
        if (!input) return;
        input.addEventListener('change', function () {
            if (label) label.textContent = input.files.length ? input.files[0].name : '';
            document.dispatchEvent(new CustomEvent('st:files-changed'));
        });
        ['dragenter', 'dragover'].forEach(function (ev) {
            zone.addEventListener(ev, function (e) { e.preventDefault(); zone.classList.add('over'); });
        });
        ['dragleave', 'drop'].forEach(function (ev) {
            zone.addEventListener(ev, function (e) { e.preventDefault(); zone.classList.remove('over'); });
        });
        zone.addEventListener('drop', function (e) {
            if (e.dataTransfer && e.dataTransfer.files.length) {
                input.files = e.dataTransfer.files;
                input.dispatchEvent(new Event('change'));
            }
        });
    });

    // ---------- Application form ----------
    var appForm = $('#application-form');
    if (appForm) {
        var cards = $all('.program-card', appForm);
        var course = $('[name=Course]', appForm);
        var year = $('[name=YearLevel]', appForm);
        var gwa = $('[name=Gwa]', appForm);
        var sum = {
            program: $('#sum-program'), course: $('#sum-course'), year: $('#sum-year'),
            gwa: $('#sum-gwa'), docs: $('#sum-docs'), warn: $('#sum-warn'), warnText: $('#sum-warn-text')
        };
        var submitBtn = $('#submit-btn');
        var submitHint = $('#submit-hint');

        function selectedCard() {
            return cards.filter(function (c) { return $('input', c).checked; })[0];
        }
        function refreshForm() {
            cards.forEach(function (c) { c.classList.toggle('selected', $('input', c).checked); });
            var card = selectedCard();
            var name = card ? card.getAttribute('data-name') : '—';
            sum.program.textContent = name;
            sum.course.textContent = course.value || '—';
            sum.year.textContent = year.value || '—';
            sum.gwa.textContent = gwa.value ? fmt2(parseFloat(gwa.value)) : '—';

            var have = 0;
            ['cor', 'gradeSlip'].forEach(function (n) {
                var input = $('[name=' + n + ']', appForm);
                var existing = input && input.getAttribute('data-existing') === 'true';
                if (existing || (input && input.files && input.files.length)) have++;
            });
            sum.docs.textContent = have + ' of 2';
            if (submitBtn) {
                submitBtn.disabled = have < 2;
                if (submitHint) submitHint.classList.toggle('hidden', have >= 2);
            }

            // Heads up when GWA is above the program limit.
            var warn = '';
            if (card && gwa.value) {
                var max = parseFloat(card.getAttribute('data-max'));
                var g = parseFloat(gwa.value);
                if (!isNaN(max) && !isNaN(g) && g > max) {
                    warn = 'GWA ' + fmt2(g) + ' exceeds the ' + fmt2(max) + ' limit for ' + name +
                        '. You can still submit, and it will be flagged as ineligible.';
                }
            }
            sum.warn.classList.toggle('hidden', !warn);
            sum.warnText.textContent = warn;
        }
        appForm.addEventListener('input', refreshForm);
        appForm.addEventListener('change', refreshForm);
        document.addEventListener('st:files-changed', refreshForm);
        refreshForm();
    }

    // ---------- GWA calculator ----------
    var calc = $('#gwa-form');
    if (calc) {
        var body = $('#subject-rows');
        var tpl = $('#subject-template');
        var scale = $('.scale', calc);
        var cuts = scale ? {
            good: parseFloat(scale.getAttribute('data-good')),
            warning: parseFloat(scale.getAttribute('data-warning')),
            probation: parseFloat(scale.getAttribute('data-probation'))
        } : null;

        function renumber() {
            $all('.subject-row', body).forEach(function (row, i) {
                $all('input', row).forEach(function (inp) {
                    var n = inp.getAttribute('name');
                    if (n) inp.setAttribute('name', n.replace(/Rows\[\d+\]/, 'Rows[' + i + ']'));
                });
            });
        }
        function standingFor(g) {
            if (!cuts) return '';
            if (g <= cuts.good) return 'Good Standing';
            if (g <= cuts.warning) return 'Warning';
            if (g <= cuts.probation) return 'Probation';
            return 'Terminated';
        }
        function recalc() {
            var weighted = 0, units = 0, subjects = 0;
            $all('.subject-row', body).forEach(function (row) {
                var u = parseFloat($('[data-units]', row).value);
                var g = parseFloat($('[data-grade]', row).value);
                if (u > 0 && g >= 1 && g <= 5) { weighted += u * g; units += u; subjects++; }
            });
            var out = $('#calc-gwa'), stand = $('#calc-standing'), meta = $('#calc-meta'), formula = $('#calc-formula');
            if (!units) {
                out.textContent = '—'; stand.textContent = '—'; meta.textContent = '0 units · 0 subjects';
                formula.textContent = 'GWA = Σ(grade × units) ÷ Σ(units)';
                var m0 = $('[data-scale-marker]', calc); if (m0) m0.style.display = 'none';
                return;
            }
            var gwaVal = round2(weighted / units);
            out.textContent = fmt2(gwaVal);
            stand.textContent = standingFor(gwaVal);
            meta.textContent = units + ' units · ' + subjects + ' subject' + (subjects === 1 ? '' : 's');
            formula.textContent = 'GWA = Σ(grade × units) ÷ Σ(units) = ' + (Math.round(weighted * 100) / 100) + ' ÷ ' + units;
            var marker = $('[data-scale-marker]', calc);
            if (marker) {
                marker.style.display = '';
                marker.style.left = Math.max(0, Math.min(100, (gwaVal - 1) / 4 * 100)) + '%';
            }
        }
        calc.addEventListener('input', recalc);
        var addBtn = $('#add-subject');
        if (addBtn) addBtn.addEventListener('click', function () {
            var node = tpl.content.firstElementChild.cloneNode(true);
            body.appendChild(node);
            renumber();
            var first = $('input', node); if (first) first.focus();
        });
        body.addEventListener('click', function (e) {
            var btn = e.target.closest('[data-remove-row]');
            if (!btn) return;
            if ($all('.subject-row', body).length > 1) {
                btn.closest('.subject-row').remove();
                renumber();
                recalc();
            }
        });
        recalc();
    }

    // ---------- Program form: rubric rows + live weight total ----------
    var prog = $('#program-form');
    if (prog) {
        var crit = $('#criteria-rows');
        var ctpl = $('#criteria-template');
        function renumberCrit() {
            $all('.criteria-row', crit).forEach(function (row, i) {
                $all('input', row).forEach(function (inp) {
                    var n = inp.getAttribute('name');
                    if (n) inp.setAttribute('name', n.replace(/Criteria\[\d+\]/, 'Criteria[' + i + ']'));
                });
            });
        }
        function weightTotal() {
            var total = 0, count = 0;
            $all('[data-weight]', crit).forEach(function (w) {
                var v = parseFloat(w.value); if (!isNaN(v)) total += v; count++;
            });
            var t = $('#weight-total'), ok = $('#weight-ok');
            if (t) t.textContent = (Math.round(total * 100) / 100) + '%';
            if (ok) ok.classList.toggle('hidden', !(count > 0 && Math.abs(total - 100) < 0.001));
            var bad = $('#weight-bad');
            if (bad) bad.classList.toggle('hidden', count === 0 || Math.abs(total - 100) < 0.001);
        }
        $('#add-criterion').addEventListener('click', function () {
            crit.appendChild(ctpl.content.firstElementChild.cloneNode(true));
            renumberCrit(); weightTotal();
        });
        crit.addEventListener('click', function (e) {
            var btn = e.target.closest('[data-remove-row]');
            if (!btn) return;
            btn.closest('.criteria-row').remove();
            renumberCrit(); weightTotal();
        });
        crit.addEventListener('input', weightTotal);
        weightTotal();
    }

    // ---------- Review page: live weighted rubric total ----------
    var rubric = $('#rubric-form');
    if (rubric) {
        function rubricTotal() {
            var total = 0, all = true;
            $all('[data-score]', rubric).forEach(function (inp) {
                var w = parseFloat(inp.getAttribute('data-weight'));
                var v = parseFloat(inp.value);
                var meter = $('#meter-' + inp.getAttribute('data-id'));
                if (isNaN(v)) { all = false; if (meter) meter.style.width = '0%'; return; }
                total += v * w / 100;
                if (meter) meter.style.width = Math.max(0, Math.min(100, v)) + '%';
            });
            var out = $('#rubric-total');
            if (out) out.textContent = all ? (Math.round(total * 10) / 10).toString() : '—';
        }
        rubric.addEventListener('input', rubricTotal);
        rubricTotal();
    }
})();
