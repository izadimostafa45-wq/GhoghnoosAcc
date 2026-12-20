(() => {
    'use strict';

    const nativeValue = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value');
    const nativeType = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'type');
    if (!nativeValue || !nativeType) return;

    const moneyFieldPattern = /(?:amount|price|cost|debit|credit|balance|discount|paid|payable|receivable|unitprice|paymentamount|totalamount|purchaseprice|saleprice)/i;
    const moneyLabelPattern = /(?:مبلغ|قیمت|بها|بدهکار|بستانکار|تخفیف)/;
    const excludedPattern = /(?:quantity|qty|stock|taxrate|percent|percentage|salesstart|purchasestart|receiptstart|paymentstart|minimumstock|number|rate)/i;

    function normalize(value) {
        let text = String(value ?? '')
            .replace(/[۰-۹]/g, digit => String(digit.charCodeAt(0) - 1776))
            .replace(/[٠-٩]/g, digit => String(digit.charCodeAt(0) - 1632))
            .replace(/[٬،,\s]/g, '')
            .replace(/٫/g, '.');
        let sign = '';
        if (text.startsWith('-')) {
            sign = '-';
            text = text.slice(1);
        }
        text = text.replace(/-/g, '').replace(/[^0-9.]/g, '');
        const dot = text.indexOf('.');
        if (dot >= 0) text = text.slice(0, dot + 1) + text.slice(dot + 1).replace(/\./g, '');
        return sign + text;
    }

    function format(value) {
        const raw = normalize(value);
        if (!raw || raw === '-' || raw === '.' || raw === '-.') return raw;
        const negative = raw.startsWith('-') ? '-' : '';
        const unsigned = negative ? raw.slice(1) : raw;
        const parts = unsigned.split('.');
        parts[0] = parts[0].replace(/\B(?=(\d{3})+(?!\d))/g, ',');
        return negative + parts.join('.');
    }

    function isMoneyInput(input) {
        if (!(input instanceof HTMLInputElement) || input.dataset.moneyInput === 'true') return false;
        if (input.dataset.moneyInput === 'false' || nativeType.get.call(input) !== 'number') return false;

        const fieldName = [input.id, input.name, input.className, input.dataset.field]
            .filter(Boolean).join(' ');
        if (excludedPattern.test(fieldName)) return false;
        if (moneyFieldPattern.test(fieldName)) return true;

        const label = input.closest('label');
        if (label && moneyLabelPattern.test(label.textContent || '') &&
            !/(?:درصد|نرخ|تعداد|موجودی|شماره)/.test(label.textContent || '')) return true;

        if (input.id) {
            const externalLabel = document.querySelector('label[for="' + CSS.escape(input.id) + '"]');
            if (externalLabel && moneyLabelPattern.test(externalLabel.textContent || '') &&
                !/(?:درصد|نرخ|تعداد|موجودی|شماره)/.test(externalLabel.textContent || '')) return true;
        }

        return false;
    }

    function setup(input) {
        if (!isMoneyInput(input)) return;

        const originalType = nativeType.get.call(input);
        let rawValue = normalize(nativeValue.get.call(input));
        input.dataset.moneyInput = 'true';
        input.dataset.moneyOriginalType = originalType;

        nativeType.set.call(input, 'text');
        input.setAttribute('inputmode', 'decimal');
        input.setAttribute('autocomplete', 'off');
        nativeValue.set.call(input, format(rawValue));

        Object.defineProperty(input, 'value', {
            configurable: true,
            enumerable: true,
            get() { return rawValue; },
            set(value) {
                rawValue = normalize(value);
                nativeValue.set.call(this, format(rawValue));
                validate();
            }
        });

        function validate() {
            let message = '';
            const value = rawValue === '' || rawValue === '-' || rawValue === '.' || rawValue === '-.'
                ? NaN : Number(rawValue);
            if (input.required && !rawValue) message = 'تکمیل این فیلد الزامی است.';
            else if (rawValue && !Number.isFinite(value)) message = 'مبلغ واردشده معتبر نیست.';
            else if (rawValue && input.hasAttribute('min') && value < Number(input.getAttribute('min'))) message = 'مبلغ از حداقل مجاز کمتر است.';
            else if (rawValue && input.hasAttribute('max') && value > Number(input.getAttribute('max'))) message = 'مبلغ از حداکثر مجاز بیشتر است.';
            else if (rawValue && input.hasAttribute('step') && Number(input.getAttribute('step')) > 0) {
                const step = Number(input.getAttribute('step'));
                const base = input.hasAttribute('min') ? Number(input.getAttribute('min')) : 0;
                if (Math.abs((value - base) / step - Math.round((value - base) / step)) > 1e-7) {
                    message = 'تعداد ارقام اعشاری مبلغ معتبر نیست.';
                }
            }
            input.setCustomValidity(message);
        }

        input.addEventListener('input', () => {
            const displayValue = nativeValue.get.call(input);
            const caret = input.selectionStart;
            const beforeCaret = caret == null ? '' : displayValue.slice(0, caret);
            const logicalCaret = normalize(beforeCaret).length;
            rawValue = normalize(displayValue);
            nativeValue.set.call(input, format(rawValue));
            validate();

            if (caret != null && document.activeElement === input) {
                const formatted = nativeValue.get.call(input);
                let seen = 0;
                let nextCaret = formatted.length;
                if (logicalCaret === 0) nextCaret = 0;
                else {
                    for (let i = 0; i < formatted.length; i++) {
                        if (formatted[i] !== ',') seen++;
                        if (seen >= logicalCaret) {
                            nextCaret = i + 1;
                            break;
                        }
                    }
                }
                try { input.setSelectionRange(nextCaret, nextCaret); } catch {}
            }
        }, true);

        input.addEventListener('blur', () => {
            rawValue = normalize(nativeValue.get.call(input));
            nativeValue.set.call(input, format(rawValue));
            validate();
        });
        validate();
    }

    function scan(root) {
        if (root instanceof HTMLInputElement) setup(root);
        if (root && root.querySelectorAll) root.querySelectorAll('input[type="number"]').forEach(setup);
    }

    scan(document);
    const observer = new MutationObserver(records => {
        for (const record of records) {
            for (const node of record.addedNodes) {
                if (node.nodeType === Node.ELEMENT_NODE) scan(node);
            }
        }
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });

    document.addEventListener('reset', event => {
        const form = event.target;
        if (!(form instanceof HTMLFormElement)) return;
        setTimeout(() => {
            form.querySelectorAll('input[data-money-input="true"]').forEach(input => {
                input.value = nativeValue.get.call(input);
            });
        }, 0);
    });
})();