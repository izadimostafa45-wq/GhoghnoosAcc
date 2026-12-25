(() => {
    const $ = id => document.getElementById(id);
    const transcript = $('voiceInvoiceTranscript');
    const status = $('voiceInvoiceStatus');
    const startButton = $('voiceInvoiceStart');
    const stopButton = $('voiceInvoiceStop');
    const applyButton = $('voiceInvoiceApply');
    if (!transcript || !status || !startButton || !stopButton || !applyButton) return;

    const normalize = value => String(value || '')
        .replace(/[يى]/g, 'ی').replace(/ك/g, 'ک')
        .replace(/[۰-۹]/g, d => String('۰۱۲۳۴۵۶۷۸۹'.indexOf(d)))
        .replace(/[٠-٩]/g, d => String('٠١٢٣٤٥٦٧٨٩'.indexOf(d)))
        .replace(/[،,؛;.!؟?]/g, ' ').replace(/\s+/g, ' ').trim().toLowerCase();

    const digitNumber = value => {
        const cleaned = normalize(value).replace(/[٬,،\s]/g, '');
        if (!cleaned || !/^-?\d+(\.\d+)?$/.test(cleaned)) return null;
        const n = Number(cleaned);
        return Number.isFinite(n) ? n : null;
    };

    const smallNumbers = {
        'صفر':0,'یک':1,'یه':1,'یکی':1,'دو':2,'سه':3,'چهار':4,'پنج':5,'شش':6,'شیش':6,'هفت':7,'هشت':8,'نه':9,
        'ده':10,'یازده':11,'دوازده':12,'سیزده':13,'چهارده':14,'پانزده':15,'شانزده':16,'هفده':17,'هجده':18,'نوزده':19,
        'بیست':20,'سی':30,'چهل':40,'پنجاه':50,'شصت':60,'هفتاد':70,'هشتاد':80,'نود':90,
        'صد':100,'یکصد':100,'دویست':200,'سیصد':300,'چهارصد':400,'پانصد':500,'ششصد':600,'هفتصد':700,'هشتصد':800,'نهصد':900
    };

    function parseNumberPhrase(raw) {
        const text = normalize(raw).replace(/^(?:به تعداد|تعداد|هر واحد|هر|قیمت واحد|قیمت|مبلغ)\s+/, '').trim();
        const digits = text.match(/-?\d+(?:\.\d+)?(?:\s*(?:هزار|میلیون|میلیارد))?/);
        if (digits) {
            const match = digits[0].match(/^(-?\d+(?:\.\d+)?)(?:\s*(هزار|میلیون|میلیارد))?$/);
            if (match) {
                const multiplier = match[2] === 'هزار' ? 1000 : match[2] === 'میلیون' ? 1000000 : match[2] === 'میلیارد' ? 1000000000 : 1;
                return Number(match[1]) * multiplier;
            }
        }
        const tokens = text.split(' ').filter(Boolean);
        let total = 0, group = 0, found = false;
        for (const token of tokens) {
            if (token === 'و') continue;
            if (Object.prototype.hasOwnProperty.call(smallNumbers, token)) {
                group += smallNumbers[token]; found = true; continue;
            }
            if (token === 'هزار') { total += (group || 1) * 1000; group = 0; found = true; continue; }
            if (token === 'میلیون') { total += (group || 1) * 1000000; group = 0; found = true; continue; }
            if (token === 'میلیارد') { total += (group || 1) * 1000000000; group = 0; found = true; continue; }
            if (found) break;
        }
        return found ? total + group : null;
    }

    function allOptions(select) {
        return [...select.options].filter(o => o.value && normalize(o.textContent).length > 1);
    }

    function findParty(text) {
        const source = normalize(text);
        const options = allOptions($('party'));
        return options
            .map(option => ({ option, name: normalize(option.textContent) }))
            .filter(x => x.name.length >= 2 && source.includes(x.name))
            .sort((a, b) => b.name.length - a.name.length)[0]?.option || null;
    }

    function findProductMatches(text, startFrom = 0) {
        const picker = document.querySelector('.invoice-stock-picker');
        if (!picker) return { picker: null, matches: [] };
        const source = normalize(text);
        const options = allOptions(picker).map(option => {
            const label = normalize(option.textContent);
            const separator = label.indexOf(' - ');
            const code = separator >= 0 ? label.slice(0, separator).trim() : '';
            const name = normalize((separator >= 0 ? label.slice(separator + 3) : label).split('(')[0].trim());
            return { option, label, name, code };
        });
        const candidates = [];
        const isWordChar = ch => !!ch && /[a-z0-9\u0600-\u06FF]/i.test(ch);
        for (const item of options) {
            const codeCanMatch = item.code && (/[a-z\u0600-\u06FF]/i.test(item.code) || source.includes('کد ' + item.code));
            for (const needle of [...new Set([item.name, codeCanMatch ? item.code : ''].filter(x => x && x.length >= 2))]) {
                let from = Math.max(0, startFrom);
                while (from < source.length) {
                    const start = source.indexOf(needle, from);
                    if (start < 0) break;
                    const end = start + needle.length;
                    if ((!isWordChar(source[start - 1]) && !isWordChar(source[end])) && start >= startFrom) {
                        candidates.push({ ...item, start, end, matchedText: needle });
                    }
                    from = start + 1;
                }
            }
        }
        candidates.sort((a, b) => a.start - b.start || b.matchedText.length - a.matchedText.length);
        const matches = [];
        for (let i = 0; i < candidates.length;) {
            const start = candidates[i].start;
            const sameStart = candidates.filter(x => x.start === start);
            const longest = Math.max(...sameStart.map(x => x.end));
            const best = sameStart.filter(x => x.end === longest);
            const distinct = [...new Map(best.map(x => [String(x.option.value), x])).values()];
            const candidate = distinct.length === 1
                ? distinct[0]
                : { start, end: longest, option: null, ambiguous: true, label: distinct.map(x => x.label).join(' / ') };
            if (!matches.length || candidate.start >= matches[matches.length - 1].end) matches.push(candidate);
            while (i < candidates.length && candidates[i].start === start) i++;
        }
        return { picker, matches };
    }

    function extractQuantity(segment) {
        const source = normalize(segment);
        const number = '(?:\\d+(?:\\.\\d+)?(?:\\s*(?:هزار|میلیون|میلیارد))?|[\\u0600-\\u06FF]+(?:\\s+و?\\s*[\\u0600-\\u06FF]+)*)';
        const explicit = [...source.matchAll(new RegExp('(?:تعداد|به تعداد)\\s*(' + number + ')', 'g'))];
        if (explicit.length) {
            const parsed = parseNumberPhrase(explicit[explicit.length - 1][1]);
            if (parsed !== null && parsed > 0) return parsed;
        }
        const units = '(?:عدد|ورق|کیلوگرم|کیلو|مترمربع|مترمکعب|متر|کیسه|بسته|دستگاه|کارتن|شاخه|تن|لیتر|گرم|جفت|قلم|حلقه|رول|حلب|قوطی|پاکت|جعبه|پالت|بندیل)';
        const withUnit = [...source.matchAll(new RegExp('(' + number + ')\\s*' + units, 'g'))];
        if (withUnit.length) {
            const parsed = parseNumberPhrase(withUnit[withUnit.length - 1][1]);
            if (parsed !== null && parsed > 0) return parsed;
        }
        const trailingDigits = source.match(/(\d+(?:\.\d+)?)\s*$/);
        if (trailingDigits) {
            const parsed = parseNumberPhrase(trailingDigits[1]);
            if (parsed !== null && parsed > 0) return parsed;
        }
        return null;
    }

    function numberBeforeProduct(text, productLabel) {
        const source = normalize(text);
        const phrase = '([\\d.]+(?:\\s*(?:هزار|میلیون|میلیارد))?|[\\u0600-\\u06FF]+(?:\\s+و?\\s*[\\u0600-\\u06FF]+)*)';
        const explicit = source.match(new RegExp('(?:تعداد|به تعداد)\\\\s*' + phrase));
        if (explicit) {
            const parsed = parseNumberPhrase(explicit[1]);
            if (parsed !== null && parsed > 0) return parsed;
        }
        const withUnit = source.match(new RegExp(phrase + '\\\\s*(?:عدد|ورق|کیلوگرم|کیلو|متر|بسته|دستگاه|کارتن)'));
        if (withUnit) {
            const parsed = parseNumberPhrase(withUnit[1]);
            if (parsed !== null && parsed > 0) return parsed;
        }
        const label = normalize(productLabel || '');
        const separator = label.indexOf(' - ');
        const productName = (separator >= 0 ? label.slice(separator + 3) : label).split('(')[0].trim();
        const index = productName ? source.indexOf(productName) : -1;
        if (index >= 0) {
            const prefix = source.slice(0, index);
            const matches = [...prefix.matchAll(/\d+(?:\.\d+)?/g)];
            if (matches.length) {
                const parsed = parseNumberPhrase(matches[matches.length - 1][0]);
                if (parsed !== null && parsed > 0) return parsed;
            }
        }
        return null;
    }

    function extractPrice(text) {
        const source = normalize(text);
        const patterns = [
            /(?:قیمت واحد|هر واحد|قیمت|با قیمت|به مبلغ)\s+([\d.]+(?:\s*(?:هزار|میلیون|میلیارد))?|[\u0600-\u06FF\s]+?)(?=\s*(?:تومان|ریال|برای|و|$))/,
            /([\d.]+(?:\s*(?:هزار|میلیون|میلیارد))?)\s*(تومان|ریال)/
        ];
        for (const pattern of patterns) {
            const match = source.match(pattern);
            if (match) {
                const parsed = parseNumberPhrase(match[1]);
                if (parsed !== null && parsed >= 0) {
                    const currency = match[2] || (source.includes('تومان') ? 'تومان' : source.includes('ریال') ? 'ریال' : null);
                    if (currency) return { value: parsed * (currency === 'تومان' ? 10 : 1), currency };
                }
            }
        }
        return null;
    }

    function detectKind(text) {
        const source = normalize(text);
        if (/فاکتور\s*خرید|خرید\s*ثبت|خرید\s*بزن/.test(source)) return 'Purchase';
        if (/فاکتور\s*فروش|فروش\s*ثبت|فروش\s*بزن/.test(source)) return 'Sales';
        return null;
    }

    function setStatus(message, isError = false) {
        status.textContent = message;
        status.style.color = isError ? '#a22c2c' : '#285d8c';
    }

    const SpeechRecognition = window.SpeechRecognition || window.webkitSpeechRecognition;
    let recognition = null;
    if (SpeechRecognition) {
        recognition = new SpeechRecognition();
        recognition.lang = 'fa-IR';
        recognition.continuous = true;
        recognition.interimResults = true;
        recognition.maxAlternatives = 1;
        recognition.onstart = () => {
            startButton.disabled = true;
            stopButton.disabled = false;
            setStatus('در حال شنیدن… فرمان را واضح بگو. پس از پایان، «توقف» را بزن.');
        };
        recognition.onresult = event => {
            let finalText = '';
            let interimText = '';
            for (let i = event.resultIndex; i < event.results.length; i++) {
                const item = event.results[i];
                if (item.isFinal) finalText += item[0].transcript + ' ';
                else interimText += item[0].transcript + ' ';
            }
            if (finalText.trim()) transcript.value = (transcript.value.trim() + ' ' + finalText.trim()).trim();
            if (interimText.trim()) setStatus('شنیده می‌شود: ' + interimText.trim());
        };
        recognition.onerror = event => {
            const messages = {
                'not-allowed': 'دسترسی میکروفون داده نشد. مجوز میکروفون مرورگر را فعال کن یا متن را دستی وارد کن.',
                'no-speech': 'گفتاری دریافت نشد؛ دوباره تلاش کن یا متن را دستی وارد کن.',
                'audio-capture': 'میکروفون پیدا نشد؛ اتصال و مجوز آن را بررسی کن.',
                'network': 'تبدیل گفتار به متن با خطای شبکه مواجه شد؛ می‌توانی متن را دستی وارد کنی.'
            };
            setStatus(messages[event.error] || ('خطا در تشخیص گفتار: ' + event.error), true);
        };
        recognition.onend = () => {
            startButton.disabled = false;
            stopButton.disabled = true;
            if (transcript.value.trim()) setStatus('گفتار دریافت شد. متن را بررسی کن و «آماده‌سازی فرم از متن» را بزن.');
        };
    } else {
        startButton.disabled = true;
        setStatus('این مرورگر تبدیل گفتار به متن را پشتیبانی نمی‌کند. متن فرمان را در کادر وارد کن و «آماده‌سازی فرم از متن» را بزن.');
    }

    startButton.addEventListener('click', () => {
        if (!recognition) return;
        try {
            transcript.focus();
            recognition.start();
        } catch {
            setStatus('تشخیص گفتار از قبل فعال است؛ ابتدا توقف را بزن.', true);
        }
    });
    stopButton.addEventListener('click', () => {
        if (recognition) recognition.stop();
        startButton.disabled = false;
        stopButton.disabled = true;
    });

    applyButton.addEventListener('click', async () => {
        const text = transcript.value.trim();
        if (!text) {
            setStatus('ابتدا فرمان را بگو یا متن آن را وارد کن.', true);
            return;
        }
        const missing = [];
        const kind = detectKind(text);
        if (kind) {
            const kindSelect = $('kind');
            if (kindSelect && !kindSelect.disabled) {
                kindSelect.value = kind;
                kindSelect.dispatchEvent(new Event('change', { bubbles: true }));
            } else if (kindSelect && kindSelect.value !== kind) {
                missing.push('نوع فاکتور با صفحه فعلی متفاوت است؛ صفحه را با نوع درست باز کن.');
            }
        }

        const party = findParty(text);
        let itemStart = 0;
        if (party) {
            $('party').value = party.value;
            $('party').dispatchEvent(new Event('change', { bubbles: true }));
            const partyName = normalize(party.textContent);
            const partyIndex = normalize(text).indexOf(partyName);
            if (partyIndex >= 0) itemStart = partyIndex + partyName.length;
        } else {
            missing.push('طرف حساب از متن به‌طور مطمئن شناسایی نشد؛ آن را دستی انتخاب کن.');
        }

        let itemText = normalize(text);
        const noteIndex = itemText.search(/\s+توضیح(?:ات)?\s+/);
        if (noteIndex >= 0) itemText = itemText.slice(0, noteIndex);
        const products = findProductMatches(itemText, itemStart);
        const matches = products.matches;

        if (!products.picker) {
            missing.push('فهرست کالاها بارگذاری نشده است؛ صفحه را بازخوانی کن و دوباره تلاش کن.');
        } else if (!matches.length) {
            missing.push('هیچ کالا یا خدمت مشخصی از فهرست شرکت در متن پیدا نشد؛ کالاها را دستی انتخاب کن.');
        } else {
            let previousEnd = itemStart;
            const prepared = [];
            for (let i = 0; i < matches.length; i++) {
                const match = matches[i];
                const nextStart = matches[i + 1]?.start ?? itemText.length;
                if (match.ambiguous || !match.option) {
                    missing.push('نام کالا در متن مبهم است (' + match.label + ')؛ این مورد را دستی انتخاب کن.');
                    previousEnd = match.end;
                    continue;
                }

                const prefix = itemText.slice(previousEnd, match.start);
                const suffix = itemText.slice(match.end, nextStart);
                let quantity = extractQuantity(prefix);
                if (quantity === null) {
                    const beforePrice = suffix.split(/(?:قیمت واحد|هر واحد|قیمت|به مبلغ)\s+/)[0];
                    quantity = extractQuantity(beforePrice);
                }

                let row = [...$('lines').rows].find(tr =>
                    !tr.dataset.stockItemId &&
                    !tr.querySelector('[data-field="description"]')?.value.trim() &&
                    !tr.querySelector('.invoice-stock-picker')?.value
                );
                if (!row) {
                    const addLine = $('addLine');
                    if (addLine) addLine.click();
                    row = $('lines').rows[$('lines').rows.length - 1];
                }
                const rowPicker = row?.querySelector('.invoice-stock-picker');
                if (!rowPicker) {
                    missing.push('ساخت ردیف برای ' + match.option.textContent + ' ناموفق بود؛ آن را دستی اضافه کن.');
                    previousEnd = match.end;
                    continue;
                }

                rowPicker.value = match.option.value;
                rowPicker.dispatchEvent(new Event('change', { bubbles: true }));
                const quantityInput = row.querySelector('[data-field="quantity"]');
                const priceInput = row.querySelector('[data-field="unitPrice"]');
                if (quantity !== null && quantity > 0) {
                    quantityInput.value = String(quantity);
                    quantityInput.dispatchEvent(new Event('input', { bubbles: true }));
                } else {
                    quantityInput.value = '';
                    quantityInput.dispatchEvent(new Event('input', { bubbles: true }));
                    missing.push('تعداد «' + match.option.textContent + '» مشخص نشد؛ تعداد این ردیف را وارد کن.');
                }

                const price = extractPrice(suffix);
                if (price) {
                    priceInput.value = String(price.value);
                    priceInput.dispatchEvent(new Event('input', { bubbles: true }));
                } else {
                    missing.push('قیمت واحد «' + match.option.textContent + '» از متن تشخیص داده نشد؛ قیمت پیش‌فرض کالا را بررسی کن.');
                }
                prepared.push(match.option.textContent);
                previousEnd = match.end;
            }
            if (matches.length > prepared.length) {
                missing.push('یک یا چند ردیف به‌دلیل ابهام ساخته نشد؛ جدول را بررسی کن.');
            }
        }

        const notes = $('notes');
        const originalText = transcript.value.trim();
        const noteMatch = originalText.match(/توضیح(?:ات)?\s+(.+)$/);
        if (notes && noteMatch) notes.value = noteMatch[1].trim();

        const summary = [
            kind ? 'نوع: ' + (kind === 'Sales' ? 'فروش' : 'خرید') : 'نوع فاکتور تغییر نکرد.',
            party ? 'طرف حساب: ' + party.textContent : null,
            matches.length ? 'تعداد کالا/خدمت شناسایی‌شده: ' + matches.length : null,
            'هیچ فاکتوری ذخیره یا نهایی نشده است.'
        ].filter(Boolean);
        setStatus(summary.join('\n') + (missing.length ? '\nموارد نیازمند بررسی:\n• ' + missing.join('\n• ') : '\nفرم آماده است؛ همه ردیف‌ها و مقادیر را قبل از ذخیره بازبینی کن.'));
        const form = $('party');
        if (form) form.scrollIntoView({ behavior: 'smooth', block: 'center' });
    });

    setStatus(SpeechRecognition
        ? 'برای ثبت صوتی، اجازه دسترسی میکروفون را بده؛ همچنین می‌توانی متن فرمان را دستی وارد کنی.'
        : 'این مرورگر تشخیص گفتار ندارد؛ متن فرمان را دستی وارد کن.');
})();
