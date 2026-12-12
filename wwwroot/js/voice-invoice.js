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

    function findProduct(text) {
        const source = normalize(text);
        const picker = document.querySelector('.invoice-stock-picker');
        if (!picker) return { picker: null, option: null };
        const options = allOptions(picker).map(option => {
            const label = normalize(option.textContent);
            const separator = label.indexOf(' - ');
            const code = separator >= 0 ? label.slice(0, separator).trim() : '';
            const name = normalize((separator >= 0 ? label.slice(separator + 3) : label).split('(')[0].trim());
            return { option, label, name, code };
        });
        const matches = options.filter(x =>
            (x.name.length >= 2 && source.includes(x.name)) ||
            (x.code.length >= 2 && source.includes(x.code))
        ).sort((a, b) => Math.max(b.name.length, b.code.length) - Math.max(a.name.length, a.code.length));
        return { picker, option: matches[0]?.option || null };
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

        // Prefer the existing server-side GapGPT model for natural-language understanding.
        // If it is temporarily unavailable, continue with the older local parser below.
        try {
            setStatus('در حال تحلیل فرمان با هوش مصنوعی و تطبیق با اطلاعات شرکت…');
            const response = await fetch('/api/assistant/invoice-command', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'Accept': 'application/json' },
                body: JSON.stringify({ command: text })
            });
            const raw = await response.text();
            let data = {};
            try { data = raw ? JSON.parse(raw) : {}; } catch {}
            if (!response.ok) throw new Error(data.message || data.detail || data.title || ('خطای سرور ' + response.status));

            const aiMissing = [];
            const kindSelect = $('kind');
            if (data.kind && kindSelect) {
                if (!kindSelect.disabled || kindSelect.value === data.kind) {
                    kindSelect.value = data.kind;
                    kindSelect.dispatchEvent(new Event('change', { bubbles: true }));
                } else {
                    aiMissing.push('نوع فاکتور با صفحه فعلی متفاوت است؛ صفحه فروش/خرید درست را باز کن.');
                }
            }

            if (data.party?.id) {
                $('party').value = String(data.party.id);
                $('party').dispatchEvent(new Event('change', { bubbles: true }));
            } else {
                $('party').value = '';
                $('party').dispatchEvent(new Event('change', { bubbles: true }));
                aiMissing.push(data.partyCandidates?.length
                    ? 'چند طرف حساب مشابه پیدا شد؛ طرف حساب درست را از فهرست فرم انتخاب کن.'
                    : 'طرف حساب به‌طور قطعی پیدا نشد؛ آن را از فهرست فرم انتخاب کن.');
            }

            if (data.invoiceDate) $('invoiceDate').value = data.invoiceDate;
            if (data.notes) $('notes').value = data.notes;

            const tbody = $('lines');
            if (tbody && Array.isArray(data.lines) && data.lines.length) {
                const hasExistingValues = [...tbody.rows].some(row =>
                    Boolean(row.querySelector('[data-field="description"]')?.value.trim()) ||
                    Number(row.querySelector('[data-field="unitPrice"]')?.value || 0) > 0 ||
                    Number(row.querySelector('[data-field="discount"]')?.value || 0) > 0 ||
                    Boolean(row.querySelector('.invoice-stock-picker')?.value));
                if (hasExistingValues && !window.confirm('تحلیل فرمان، ردیف‌های فعلی فاکتور را جایگزین می‌کند. ادامه می‌دهی؟')) {
                    setStatus('فرم فعلی حفظ شد؛ برای جلوگیری از حذف اطلاعات، تحلیل فرمان لغو شد.');
                    return;
                }
                tbody.replaceChildren();
                for (const line of data.lines) {
                    $('addLine')?.click();
                    const row = tbody.lastElementChild;
                    if (!row) continue;
                    const picker = row.querySelector('.invoice-stock-picker');
                    const description = row.querySelector('[data-field="description"]');
                    if (picker && line.stockItemId) {
                        picker.value = String(line.stockItemId);
                        picker.dispatchEvent(new Event('change', { bubbles: true }));
                    } else if (description && line.itemName) {
                        description.value = line.itemName;
                        description.dispatchEvent(new Event('input', { bubbles: true }));
                    }
                    const quantity = row.querySelector('[data-field="quantity"]');
                    const unitPrice = row.querySelector('[data-field="unitPrice"]');
                    const discount = row.querySelector('[data-field="discount"]');
                    if (quantity && line.quantity != null) {
                        quantity.value = String(line.quantity);
                        quantity.dispatchEvent(new Event('input', { bubbles: true }));
                    }
                    if (unitPrice && line.unitPrice != null) {
                        unitPrice.value = String(line.unitPrice);
                        unitPrice.dispatchEvent(new Event('input', { bubbles: true }));
                    }
                    if (discount && line.discount != null) {
                        discount.value = String(line.discount);
                        discount.dispatchEvent(new Event('input', { bubbles: true }));
                    }
                    if (line.matchStatus !== 'matched') {
                        aiMissing.push(line.candidates?.length
                            ? 'برای «' + (line.itemName || 'یکی از اقلام') + '» چند کالا مشابه پیدا شد؛ کالا را در ردیف انتخاب کن.'
                            : 'کالای «' + (line.itemName || 'نامشخص') + '» به‌طور قطعی تطبیق نشد؛ ردیف را بررسی کن.');
                    }
                    if (line.quantity == null) aiMissing.push('تعداد «' + (line.itemName || 'یکی از اقلام') + '» را بررسی کن.');
                    if (line.unitPrice == null) aiMissing.push('قیمت «' + (line.itemName || 'یکی از اقلام') + '» را وارد کن.');
                }
            } else {
                aiMissing.push('هیچ قلم فاکتوری استخراج نشد؛ ردیف کالا را دستی اضافه کن.');
            }

            if (Array.isArray(data.questions)) aiMissing.push(...data.questions);
            const uniqueMissing = [...new Set(aiMissing)];
            const summary = [
                'تحلیل هوشمند فرمان انجام شد.',
                data.party?.name ? 'طرف حساب: ' + data.party.name : null,
                data.kind ? 'نوع: ' + (data.kind === 'Sales' ? 'فروش' : 'خرید') : null,
                'فاکتور هنوز ذخیره یا نهایی نشده است.'
            ].filter(Boolean);
            setStatus(summary.join('\n') + (uniqueMissing.length
                ? '\nموارد نیازمند بررسی:\n• ' + uniqueMissing.join('\n• ')
                : '\nفرم آماده است؛ قبل از ذخیره همه مقادیر را بازبینی کن.'));
            $('party')?.scrollIntoView({ behavior: 'smooth', block: 'center' });
            return;
        } catch (error) {
            setStatus('تحلیل هوشمند در دسترس نبود؛ از تشخیص ساده استفاده می‌کنم. ' + (error.message || ''));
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
        if (party) {
            $('party').value = party.value;
            $('party').dispatchEvent(new Event('change', { bubbles: true }));
        } else {
            missing.push('طرف حساب از متن به‌طور مطمئن شناسایی نشد؛ آن را دستی انتخاب کن.');
        }

        let product = findProduct(text);
        if (!product.picker) {
            const addLine = $('addLine');
            if (addLine) addLine.click();
            await new Promise(resolve => setTimeout(resolve, 150));
            product = findProduct(text);
        }
        let productName = '';
        if (product.picker && product.option) {
            product.picker.value = product.option.value;
            product.picker.dispatchEvent(new Event('change', { bubbles: true }));
            productName = product.option.textContent;
            const quantity = numberBeforeProduct(text, productName);
            if (quantity !== null && quantity > 0) {
                const row = product.picker.closest('tr');
                const quantityInput = row?.querySelector('[data-field="quantity"]');
                if (quantityInput) {
                    quantityInput.value = String(quantity);
                    quantityInput.dispatchEvent(new Event('input', { bubbles: true }));
                }
            } else {
                missing.push('تعداد به‌طور مطمئن تشخیص داده نشد؛ تعداد را در ردیف کالا بررسی کن.');
            }
            const price = extractPrice(text);
            if (price) {
                const row = product.picker.closest('tr');
                const priceInput = row?.querySelector('[data-field="unitPrice"]');
                if (priceInput) {
                    priceInput.value = String(price.value);
                    priceInput.dispatchEvent(new Event('input', { bubbles: true }));
                }
            } else {
                missing.push('قیمت از گفتار تشخیص داده نشد؛ قیمت واحد را بررسی کن.');
            }
        } else {
            missing.push('کالا یا خدمت از فهرست شرکت به‌طور مطمئن شناسایی نشد؛ از فهرست همان ردیف انتخابش کن.');
        }

        const notes = $('notes');
        if (notes && /توضیح(?:ات)?\s+/.test(normalize(text))) {
            const match = text.match(/توضیح(?:ات)?\s+(.+)$/);
            if (match) notes.value = match[1].trim();
        }

        const summary = [
            kind ? 'نوع: ' + (kind === 'Sales' ? 'فروش' : 'خرید') : 'نوع فاکتور تغییر نکرد.',
            party ? 'طرف حساب: ' + party.textContent : null,
            product.option ? 'کالا/خدمت: ' + product.option.textContent : null,
            'هیچ فاکتوری ذخیره یا نهایی نشده است.'
        ].filter(Boolean);
        setStatus(summary.join('\n') + (missing.length ? '\nموارد نیازمند بررسی:\n• ' + missing.join('\n• ') : '\nفرم آماده است؛ قبل از ذخیره همه مقادیر را بازبینی کن.'));
        const form = $('party');
        if (form) form.scrollIntoView({ behavior: 'smooth', block: 'center' });
    });

    setStatus(SpeechRecognition
        ? 'برای ثبت صوتی، اجازه دسترسی میکروفون را بده؛ همچنین می‌توانی متن فرمان را دستی وارد کنی.'
        : 'این مرورگر تشخیص گفتار ندارد؛ متن فرمان را دستی وارد کن.');
})();
