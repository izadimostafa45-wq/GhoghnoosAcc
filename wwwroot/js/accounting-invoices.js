
(() => {
 // Keep invoice-page JavaScript inside this script block; shared by both Sales and Purchase routes.
 const $=id=>document.getElementById(id), money=n=>Number(n||0).toLocaleString('fa-IR',{maximumFractionDigits:2}); let accounts=[],stockItems=[],parties=[],editingInvoiceId=null,companyTaxRate=10;
 const stockValidationStyle=document.createElement('style');stockValidationStyle.textContent='td:has(.invoice-quantity-cell){vertical-align:top}.invoice-quantity-cell{display:flex;flex-direction:column;align-items:stretch;gap:4px;min-width:76px}.invoice-quantity-cell input{flex:0 0 auto;margin:0;align-self:stretch}.invoice-stock-hint{display:block;color:#71849b;font-size:10px;line-height:1.6;white-space:normal;min-height:1em}.invoice-stock-hint.over{color:#c62828;font-weight:700}.invoice-stock-over{color:#c62828!important;border-color:#c62828!important;background:#fff5f5!important}';document.head.append(stockValidationStyle);

 const amountInPersianWords = value => {
   let n = Math.round(Math.abs(Number(value) || 0));
   if (!n) return 'صفر';
   const ones = ['','یک','دو','سه','چهار','پنج','شش','هفت','هشت','نه'];
   const teens = ['ده','یازده','دوازده','سیزده','چهارده','پانزده','شانزده','هفده','هجده','نوزده'];
   const tens = ['','','بیست','سی','چهل','پنجاه','شصت','هفتاد','هشتاد','نود'];
   const hundreds = ['','یکصد','دویست','سیصد','چهارصد','پانصد','ششصد','هفتصد','هشتصد','نهصد'];
   const scales = ['','هزار','میلیون','میلیارد','تریلیون'];
   const underThousand = x => {
     const parts = [];
     if (x >= 100) { parts.push(hundreds[Math.floor(x / 100)]); x %= 100; }
     if (x >= 10 && x < 20) { parts.push(teens[x - 10]); x = 0; }
     else {
       if (x >= 20) { parts.push(tens[Math.floor(x / 10)]); x %= 10; }
       if (x > 0) parts.push(ones[x]);
     }
     return parts.join(' و ');
   };
   const parts = [];
   let scale = 0;
   while (n > 0 && scale < scales.length) {
     const chunk = n % 1000;
     if (chunk) parts.unshift(underThousand(chunk) + (scales[scale] ? ' ' + scales[scale] : ''));
     n = Math.floor(n / 1000);
     scale++;
   }
   return (value < 0 ? 'منفی ' : '') + parts.join(' و ');
 };

 const requestedKind=new URLSearchParams(window.location.search).get('kind');
 if(requestedKind==='Sales'||requestedKind==='Purchase') { $('kind').value=requestedKind; $('kind').disabled=true; const kindField=$('kind').closest('.invoice-kind-field'); if(kindField)kindField.hidden=true; }
 $('party').addEventListener('change',updateOfficialInvoiceHint);
 $('kind').addEventListener('change',()=>{ $('kind').disabled=false; for(const tr of $('lines').rows){const item=stockItems.find(x=>x.id===Number(tr.dataset.stockItemId));const price=tr.querySelector('[data-field="unitPrice"]');if(item&&price)price.value=$('kind').value==='Purchase'?item.purchasePrice:item.salePrice;} calculate(); });
 const today=new Date(); $('invoiceDate').value=new Date(today.getTime()-today.getTimezoneOffset()*60000).toISOString().slice(0,10);
 function addLine(line={description:'',quantity:1,unitPrice:0,discount:0,taxRate:0}) {
   const tr=document.createElement('tr');tr.dataset.stockItemId=line.stockItemId||'';
   const descriptionCell=document.createElement('td'),descriptionText=document.createElement('span');
   descriptionText.className='invoice-line-description';descriptionText.textContent=line.description||'';
   const descriptionInput=document.createElement('input');descriptionInput.type='hidden';descriptionInput.dataset.field='description';descriptionInput.value=line.description||'';
   descriptionCell.append(descriptionText,descriptionInput);tr.append(descriptionCell);
   for(const [key,value] of [['quantity',line.quantity??1],['unitPrice',line.unitPrice??0],['discount',line.discount||0]]) {
     const td=document.createElement('td'),input=document.createElement('input');input.dataset.field=key;input.type='number';input.value=value;input.min='0';input.step=key==='quantity'?'0.001':'0.01';input.addEventListener('input',calculate);if(key==='quantity'){const wrap=document.createElement('div'),hint=document.createElement('small');wrap.className='invoice-quantity-cell';hint.className='invoice-stock-hint';hint.hidden=true;wrap.append(input,hint);td.append(wrap);}else td.append(input);tr.append(td);
   }
   const amount=document.createElement('td');amount.className='line-total';amount.textContent='۰';tr.append(amount);
   const action=document.createElement('td'),remove=document.createElement('button');remove.type='button';remove.className='secondary';remove.textContent='حذف';remove.addEventListener('click',()=>{tr.remove();calculate();});action.append(remove);tr.append(action);$('lines').append(tr);calculate();return tr;
 }
 function addPickerLine(){
   const tr=document.createElement('tr');tr.className='invoice-stock-picker-line';
   const td=document.createElement('td'),wrap=document.createElement('div');wrap.className='invoice-stock-picker-wrap';
   const input=pickerTemplate.cloneNode(false);input.id='invoiceStockPicker';input.value='';input.setAttribute('aria-expanded','false');wrap.append(input);td.append(wrap);tr.append(td);
   for(const key of ['quantity','unitPrice','discount']){const cell=document.createElement('td'),field=document.createElement('input');field.type='number';field.value=key==='quantity'?'1':'0';field.min='0';field.step=key==='quantity'?'0.001':'0.01';field.dataset.field=key;field.addEventListener('input',calculate);if(key==='quantity'){const wrap=document.createElement('div'),hint=document.createElement('small');wrap.className='invoice-quantity-cell';hint.className='invoice-stock-hint';hint.hidden=true;wrap.append(field,hint);cell.append(wrap);}else cell.append(field);tr.append(cell);}
   const amount=document.createElement('td');amount.className='line-total';amount.textContent='۰';tr.append(amount);tr.append(document.createElement('td'));$('lines').append(tr);return input;
 }
 function updateStockValidation(){const rows=[...$('lines').rows].filter(tr=>!tr.classList.contains('invoice-stock-picker-line'));const requested=new Map();if($('kind').value==='Sales'){for(const tr of rows){const item=stockItems.find(x=>x.id===Number(tr.dataset.stockItemId));if(item&&item.kind!=='Service'){const quantity=Number(tr.querySelector('[data-field="quantity"]')?.value)||0;requested.set(item.id,(requested.get(item.id)||0)+quantity);}}}let hasOverstock=false;for(const tr of rows){const item=stockItems.find(x=>x.id===Number(tr.dataset.stockItemId));const input=tr.querySelector('[data-field="quantity"]'),hint=tr.querySelector('.invoice-stock-hint');if(!input||!hint)continue;const controlled=$('kind').value==='Sales'&&item&&item.kind!=='Service';const over=!!controlled&&(requested.get(item.id)||0)>Number(item.stock||0);if(over)hasOverstock=true;input.classList.toggle('invoice-stock-over',over);hint.classList.toggle('over',over);hint.hidden=!controlled;if(controlled)hint.textContent='موجودی انبار: '+money(item.stock)+' '+(item.unit||'');}const saveButton=$('saveDraft');if(saveButton)saveButton.disabled=hasOverstock;}
 function insufficientStockMessage(lines){if($('kind').value!=='Sales')return '';const requested=new Map();for(const line of lines){if(!line.stockItemId)continue;const item=stockItems.find(x=>x.id===Number(line.stockItemId));if(!item||item.kind==='Service')continue;requested.set(item.id,(requested.get(item.id)||0)+Number(line.quantity||0));}for(const [id,quantity] of requested){const item=stockItems.find(x=>x.id===id);const stock=Number(item?.stock||0);if(quantity>stock)return 'موجودی کالای «'+(item?.name||'')+'» کافی نیست. موجودی انبار: '+money(stock)+'، تعداد فاکتور: '+money(quantity)+'.';}return '';}
 function calculate(){let subtotal=0;for(const tr of $('lines').rows){if(tr.classList.contains('invoice-stock-picker-line'))continue;const get=k=>tr.querySelector('[data-field="'+k+'"]').value;const gross=Math.max(0,Number(get('quantity'))||0)*Math.max(0,Number(get('unitPrice'))||0);const discount=Math.min(gross,Math.max(0,Number(get('discount'))||0));const base=gross-discount;subtotal+=base;tr.querySelector('.line-total').textContent=money(base);}const party=parties.find(x=>x.id===Number($('party').value));const tax=party?.wantsOfficialInvoice?Math.round((subtotal*companyTaxRate/100)*100)/100:0;$('subtotal').textContent=money(subtotal)+' ریال';$('tax').textContent=money(tax)+' ریال'+(party?.wantsOfficialInvoice?' ('+money(companyTaxRate)+'٪)':'');$('total').textContent=money(subtotal+tax)+' ریال';updateStockValidation();}
 function updateOfficialInvoiceHint(){const p=parties.find(x=>x.id===Number($('party').value));const hint=$('officialInvoiceHint');if(!hint)return;hint.textContent=!p?'ابتدا طرف حساب را انتخاب کنید.':p.wantsOfficialInvoice?'این فاکتور رسمی است؛ مالیات '+money(companyTaxRate)+'٪ به مبلغ نهایی افزوده می‌شود.':'این فاکتور غیررسمی است؛ مالیات به مبلغ نهایی افزوده نمی‌شود.';hint.style.background=p?.wantsOfficialInvoice?'#eff8f2':'#f6faff';hint.style.borderColor=p?.wantsOfficialInvoice?'#c7e7d2':'#dbe9f8';calculate();}
 async function loadParties(){const r=await fetch('/api/accounting/parties'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری اشخاص ناموفق بود');parties=data.filter(x=>x.isActive);$('party').replaceChildren(new Option('انتخاب طرف حساب',''));for(const p of parties)$('party').add(new Option(p.name,p.id));updateOfficialInvoiceHint();}
 async function loadStockItems(){const r=await fetch('/api/accounting/inventory/items'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری فهرست کالاها ناموفق بود');stockItems=data.filter(x=>x.isActive);}
 let companyLogoDataUrl=null,companyOfficialInvoices=false;
 async function loadCompanyProfile(){try{const r=await fetch('/api/accounting/settings/company-profile'),d=await r.json();if(!r.ok)throw Error(d.message||'دریافت مشخصات شرکت ناموفق بود');$('companyName').value=d.name||'';$('companyEconomicCode').value=d.economicCode||'';$('companyNationalId').value=d.nationalId||'';$('companyAddress').value=d.address||'';companyOfficialInvoices=d.isOfficialInvoices===true;$('companyOfficialInvoices').checked=companyOfficialInvoices;companyLogoDataUrl=d.logoDataUrl||null;renderCompanyLogoPreview();}catch(e){$('companyProfileMessage').textContent=e.message;}}
 function renderCompanyLogoPreview(){const wrap=$('companyLogoPreviewWrap');if(!wrap)return;wrap.hidden=!companyLogoDataUrl;if(companyLogoDataUrl)$('companyLogoPreview').src=companyLogoDataUrl;}
 $('toggleCompanySettings').addEventListener('click',()=>{$('companySettingsBody').hidden=!$('companySettingsBody').hidden;});
 $('companyLogoFile').addEventListener('change',()=>{const file=$('companyLogoFile').files?.[0];if(!file)return;if(!['image/png','image/jpeg','image/webp'].includes(file.type)){$('companyProfileMessage').textContent='فقط فایل PNG، JPG یا WebP مجاز است.';$('companyLogoFile').value='';return;}if(file.size>2*1024*1024){$('companyProfileMessage').textContent='حجم لوگو نباید بیشتر از ۲ مگابایت باشد.';$('companyLogoFile').value='';return;}const reader=new FileReader();reader.onload=()=>{companyLogoDataUrl=String(reader.result||'');renderCompanyLogoPreview();};reader.onerror=()=>{$('companyProfileMessage').textContent='خواندن فایل لوگو ناموفق بود.';};reader.readAsDataURL(file);});
 $('removeCompanyLogo').addEventListener('click',()=>{companyLogoDataUrl=null;$('companyLogoFile').value='';renderCompanyLogoPreview();});
 $('companyOfficialInvoices').addEventListener('change',()=>{companyOfficialInvoices=$('companyOfficialInvoices').checked;});
 $('saveCompanyProfile').addEventListener('click',async()=>{const name=$('companyName').value.trim();if(!name){$('companyProfileMessage').textContent='نام شرکت الزامی است.';return;}const button=$('saveCompanyProfile');button.disabled=true;try{companyOfficialInvoices=$('companyOfficialInvoices').checked;const r=await fetch('/api/accounting/settings/company-profile',{method:'PUT',headers:{'Content-Type':'application/json'},body:JSON.stringify({name,economicCode:$('companyEconomicCode').value.trim(),nationalId:$('companyNationalId').value.trim(),address:$('companyAddress').value.trim(),logoDataUrl:companyLogoDataUrl,isOfficialInvoices:companyOfficialInvoices})});const d=await r.json();if(!r.ok)throw Error(d.message||'ذخیره مشخصات شرکت ناموفق بود');$('companyProfileMessage').textContent=d.message||'مشخصات شرکت ذخیره شد.';$('companyLogoFile').value='';}catch(e){$('companyProfileMessage').textContent=e.message;}finally{button.disabled=false;}});
 async function loadTaxRate(){const r=await fetch('/api/accounting/settings/tax'),d=await r.json();if(!r.ok)throw Error(d.message||'دریافت درصد مالیات ناموفق بود');companyTaxRate=Number(d.taxRate)||0;calculate();}
 async function loadAccounts(){const r=await fetch('/api/accounting/accounts'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری حساب‌ها ناموفق بود');accounts=data.filter(x=>x.isActive);}
 function accountSelect(type,placeholder){const select=document.createElement('select');select.required=true;select.append(new Option(placeholder,''));for(const a of accounts.filter(x=>x.type===type).sort((a,b)=>a.code.localeCompare(b.code)))select.append(new Option(a.code+' - '+a.title,a.id));select.setAttribute('aria-label',placeholder);select.style.maxWidth='230px';select.style.margin='3px';return select;}
 async function loadInvoices(){const r=await fetch('/api/accounting/invoices'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری فاکتورها ناموفق بود');const selectedKind=$('kind').value;const filteredData=data.filter(x=>x.kind===selectedKind);const body=$('invoiceRows');body.replaceChildren();for(const x of filteredData){const tr=document.createElement('tr');for(const v of [x.number,x.kind==='Sales'?'فروش':'خرید',new Date(x.invoiceDate).toLocaleDateString('fa-IR'),x.partyName,money(x.total)+' ریال',money(x.amountPaid)+' ریال',money(x.remaining)+' ریال',x.status==='Posted'?'ثبت نهایی':x.status==='Cancelled'?'ابطال‌شده':'پیش‌نویس']){const td=document.createElement('td');td.textContent=v;tr.append(td);}const td=document.createElement('td');const menu=document.createElement('div');menu.className='invoice-menu';const menuTrigger=document.createElement('button');menuTrigger.type='button';menuTrigger.className='invoice-menu-trigger';menuTrigger.textContent='⋮';menuTrigger.title='عملیات فاکتور';menuTrigger.setAttribute('aria-label','عملیات فاکتور '+x.number);menuTrigger.setAttribute('aria-haspopup','true');const menuPop=document.createElement('div');menuPop.className='invoice-menu-pop';const printAction=document.createElement('button');printAction.type='button';printAction.innerHTML='<span class="menu-icon">▤</span><span>چاپ فاکتور</span>';printAction.addEventListener('click',()=>printInvoice(x.id,x));menuPop.append(printAction);if(x.status==='Draft'){const editAction=document.createElement('button');editAction.type='button';editAction.innerHTML='<span class="menu-icon">✎</span><span>ویرایش فاکتور</span>';editAction.addEventListener('click',()=>editInvoice(x.id));menuPop.append(editAction);}else if(x.status==='Posted'){const correctionAction=document.createElement('button');correctionAction.type='button';correctionAction.innerHTML='<span class="menu-icon">✎</span><span>ویرایش فاکتور</span>';correctionAction.addEventListener('click',()=>{window.location.href='/Accounting/InvoiceCorrections?invoiceId='+encodeURIComponent(x.id);});menuPop.append(correctionAction);}if(x.status==='Draft'){const removeDraft=document.createElement('button');removeDraft.type='button';removeDraft.innerHTML='<span class="menu-icon">⌫</span><span>حذف پیش‌نویس</span>';removeDraft.addEventListener('click',()=>deleteInvoice(x.id,x.number));menuPop.append(removeDraft);}else if(x.status==='Posted'||x.status==='Cancelled'){const historyAction=document.createElement('button');historyAction.type='button';historyAction.innerHTML='<span class="menu-icon">▤</span><span>سوابق مالی فاکتور</span>';historyAction.addEventListener('click',()=>showFinancialHistory(x.id,x.number));menuPop.append(historyAction);/* Final invoices are cancelled only from the financial-history window after linked transactions are resolved. */}menu.append(menuTrigger,menuPop);const positionMenu=()=>{menuPop.classList.remove('opens-left');const rect=menuTrigger.getBoundingClientRect();if(rect.left+210>window.innerWidth-8)menuPop.classList.add('opens-left');};menu.addEventListener('mouseenter',positionMenu);menu.addEventListener('focusin',positionMenu);td.append(menu);if(x.status==='Draft'){const counterparty=accountSelect(x.kind==='Sales'?'Asset':'Liability',x.kind==='Sales'?'حساب دریافتنی':'حساب پرداختنی');const operating=accountSelect(x.kind==='Sales'?'Revenue':'Expense',x.kind==='Sales'?'حساب درآمد':'حساب هزینه');const tax=accountSelect(x.kind==='Sales'?'Liability':'Asset','حساب مالیات (در صورت نیاز)');tax.required=Number(x.taxTotal)>0;if(Number(x.taxTotal)===0)tax.append(new Option('بدون مالیات',''));const b=document.createElement('button');b.textContent='ثبت نهایی و صدور سند';b.addEventListener('click',()=>postInvoice(x.id,x.kind,counterparty,operating,tax));td.append(counterparty,operating);if(Number(x.taxTotal)>0)td.append(tax);td.append(b);}tr.append(td);body.append(tr);}if(!filteredData.length){const tr=document.createElement('tr'),td=document.createElement('td');td.colSpan=9;td.textContent=data.length?'برای این نوع فاکتور موردی ثبت نشده است.':'هنوز فاکتوری ثبت نشده است.';tr.append(td);body.append(tr);}}
 async function printInvoice(id, summary, officialMode = false) {
  try {
    const response = await fetch('/api/accounting/invoices/' + id);
    const data = await response.json();
    if (!response.ok) throw Error(data.message || 'دریافت جزئیات فاکتور برای چاپ ناموفق بود');
    if (!window.GhoghnoosPrint || typeof window.GhoghnoosPrint.printDocument !== 'function') {
      throw Error('مرکز چاپ بارگذاری نشده است. صفحه را بازخوانی کنید.');
    }

    const kind = data.kind || summary.kind;
    const lines = Array.isArray(data.lines) ? data.lines : [];
    let subtotal = 0, discountTotal = 0;
    const rows = lines.map((line, index) => {
      const quantity = Number(line.quantity) || 0;
      const unitPrice = Number(line.unitPrice) || 0;
      const gross = quantity * unitPrice;
      const discount = Math.min(gross, Math.max(0, Number(line.discount) || 0));
      const lineTotal = gross - discount;
      subtotal += lineTotal;
      discountTotal += discount;
      return [
        (index + 1).toLocaleString('fa-IR'),
        line.description || '—',
        quantity.toLocaleString('fa-IR'),
        unitPrice.toLocaleString('fa-IR'),
        discount.toLocaleString('fa-IR'),
        lineTotal.toLocaleString('fa-IR', { maximumFractionDigits: 2 })
      ];
    });

    const taxTotal = Number(data.taxTotal ?? (data.isOfficial ? Math.round(subtotal * companyTaxRate) / 100 : 0)) || 0;
    const total = Number(data.total ?? summary.total ?? subtotal + taxTotal) || 0;
    const invoiceDate = new Date(data.invoiceDate || summary.invoiceDate);
    const dateText = Number.isNaN(invoiceDate.getTime()) ? '—' : invoiceDate.toLocaleDateString('fa-IR');
    const paid = Number(data.amountPaid ?? summary.amountPaid) || 0;
    const remaining = Number(data.remaining ?? summary.remaining ?? (total - paid)) || 0;
    const partyRecord = parties.find(x => x.id === Number(data.partyId ?? summary.partyId));
    const party = partyRecord?.name || data.partyName || summary.partyName || $('party').selectedOptions[0]?.textContent || '—';
    // The customer's official-invoice preference determines the print layout for sales invoices.
    let officialInvoice = kind === 'Sales' && partyRecord?.wantsOfficialInvoice === true;
    let sellerInfo = {};
    try {
      const companyResponse = await fetch('/api/accounting/settings/company-profile');
      const companyData = await companyResponse.json();
      if (companyResponse.ok) {
        sellerInfo = companyData || {};
        // Print mode is chosen explicitly from the invoice menu; this request supplies seller details/logo.
      }
    } catch (_) { /* If company settings cannot be loaded, use the non-official layout. */ }
    const isPurchase = kind === 'Purchase';
    const status = data.status || summary.status;
    const title = isPurchase ? 'فاکتور خرید' : status === 'Draft' ? 'پیش‌فاکتور' : 'فاکتور فروش';

    window.GhoghnoosPrint.printDocument({
      theme: 'invoice-premium',
      title,
      subtitle: 'سامانه حسابداری و مدیریت مالی',
      number: data.number || summary.number || '—',
      officialInvoice,
      invoiceDate: dateText,
      customerInfo: partyRecord ? {
        name: partyRecord.name,
        economicCode: partyRecord.economicCode,
        nationalId: partyRecord.nationalId,
        address: partyRecord.address
      } : { name: party },
      sellerInfo,
      metadata: [
        { label: 'تاریخ صدور', value: dateText },
        { label: isPurchase ? 'تأمین‌کننده' : 'مشتری', value: party }
      ],
      table: {
        headers: ['ردیف', 'شرح کالا یا خدمت', 'تعداد', 'قیمت واحد (ریال)', 'تخفیف (ریال)', 'مبلغ ردیف (ریال)'],
        rows
      },
      totals: [
        { label: 'جمع پس از تخفیف (ریال)', value: subtotal.toLocaleString('fa-IR', { maximumFractionDigits: 2 }) },
        { label: 'مجموع تخفیف (ریال)', value: discountTotal.toLocaleString('fa-IR', { maximumFractionDigits: 2 }) },
        { label: 'مالیات و عوارض (ریال)', value: taxTotal.toLocaleString('fa-IR', { maximumFractionDigits: 2 }) },
        { label: 'مبلغ نهایی (ریال)', value: total.toLocaleString('fa-IR', { maximumFractionDigits: 2 }), emphasis: true, followedByWords: true },
        { label: 'مبلغ نهایی به حروف', value: amountInPersianWords(total) + ' ریال', amountInWords: true },
        { label: 'پرداخت‌شده (ریال)', value: paid.toLocaleString('fa-IR', { maximumFractionDigits: 2 }) },
        { label: 'مانده حساب (ریال)', value: remaining.toLocaleString('fa-IR', { maximumFractionDigits: 2 }) }
      ],
      notes: data.notes || '',
      signatures: ['مهر و امضای صادرکننده', 'امضا / تأیید مشتری']
    });
  } catch (error) {
    $('message').textContent = error.message || 'آماده‌سازی چاپ فاکتور ناموفق بود.';
  }
}
async function refreshNumberPreview(){try{const r=await fetch('/api/accounting/settings/numbering'),d=await r.json();if(!r.ok)throw Error(d.message||'دریافت شماره بعدی ناموفق بود');$('number').value=$('kind').value==='Purchase'?d.purchaseInvoiceNextNumber:d.salesInvoiceNextNumber;}catch(e){$('message').textContent=e.message;}}
 function resetForm(){editingInvoiceId=null;$('kind').disabled=!!(requestedKind==='Sales'||requestedKind==='Purchase');$('number').value='';$('notes').value='';$('lines').replaceChildren();stockPicker=null;addPickerLine();$('saveDraft').textContent='ذخیره پیش‌نویس';const cancel=$('cancelEdit');if(cancel)cancel.remove();refreshNumberPreview();}
 async function editInvoice(id){try{const r=await fetch('/api/accounting/invoices/'+id),d=await r.json();if(!r.ok)throw Error(d.message||'دریافت فاکتور ناموفق بود');editingInvoiceId=id;$('kind').value=d.kind;$('kind').disabled=true;$('number').value=d.number;$('invoiceDate').value=new Date(d.invoiceDate).toISOString().slice(0,10);$('party').value=String(d.partyId);$('notes').value=d.notes||'';$('lines').replaceChildren();stockPicker=null;for(const line of d.lines)addLine(line);addPickerLine();$('saveDraft').textContent='ذخیره تغییرات';if(!$('cancelEdit')){const b=document.createElement('button');b.id='cancelEdit';b.type='button';b.className='secondary';b.textContent='لغو ویرایش';b.addEventListener('click',resetForm);$('saveDraft').after(b);}window.scrollTo({top:0,behavior:'smooth'});$('message').textContent='در حال ویرایش پیش‌نویس شماره '+d.number;}catch(e){$('message').textContent=e.message;}}
 async function deleteInvoice(id,number){if(!confirm('پیش‌نویس فاکتور '+number+' حذف شود؟ این کار قابل بازگشت نیست.'))return;try{const r=await fetch('/api/accounting/invoices/'+id,{method:'DELETE'}),d=await r.json();if(!r.ok)throw Error(d.message||'حذف فاکتور ناموفق بود');$('message').textContent=d.message||'پیش‌نویس حذف شد.';if(editingInvoiceId===id)resetForm();await loadInvoices();}catch(e){$('message').textContent=e.message;}}
 async function showFinancialHistory(id,number){
  const modal=$('invoiceHistoryModal'),body=$('invoiceHistoryBody'),title=$('invoiceHistoryTitle');
  if(!modal||!body||!title){$('message').textContent='پنجره سوابق مالی بارگذاری نشده است.';return;}
  title.textContent='سوابق مالی فاکتور '+number;body.replaceChildren();
  const close=()=>{modal.hidden=true;document.body.style.overflow='';};$('invoiceHistoryClose').onclick=close;modal.onclick=event=>{if(event.target===modal)close();};
  try{
   modal.hidden=false;document.body.style.overflow='hidden';
   const loading=document.createElement('p');loading.textContent='در حال دریافت سوابق مالی دقیق فاکتور...';body.append(loading);
   const r=await fetch('/api/accounting/invoices/'+id+'/financial-history'),d=await r.json();
   if(!r.ok)throw Error(d.message||'دریافت سوابق مالی ناموفق بود');
   body.replaceChildren();
   const summary=document.createElement('div');summary.className='history-summary';
   summary.textContent=(d.kind==='Purchase'?'فاکتور خرید':'فاکتور فروش')+' | طرف حساب: '+d.partyName+' | مبلغ: '+money(d.total)+' ریال | وضعیت: '+(d.status==='Posted'?'ثبت نهایی':d.status==='Cancelled'?'ابطال‌شده':'پیش‌نویس');
   body.append(summary);
   const renderJournal=(heading,journal,kind)=>{
    const section=document.createElement('section');section.className='history-section';
    const h=document.createElement('h3');h.textContent=heading;section.append(h);
    if(!journal){const p=document.createElement('p');p.className='history-muted';p.textContent='سند ثبت‌شده‌ای برای این بخش پیدا نشد.';section.append(p);body.append(section);return;}
    const meta=document.createElement('p');meta.className='history-meta';
    meta.textContent='شماره سند: '+journal.documentNumber+' | تاریخ: '+new Date(journal.documentDate).toLocaleDateString('fa-IR')+' | وضعیت: '+(journal.isPosted?'ثبت‌شده':'پیش‌نویس')+' | بدهکار: '+money(journal.debitTotal??journal.lines.reduce((s,l)=>s+Number(l.debit||0),0))+' | بستانکار: '+money(journal.creditTotal??journal.lines.reduce((s,l)=>s+Number(l.credit||0),0));
    section.append(meta);
    if(journal.balanced===false){const warning=document.createElement('p');warning.className='history-warning';warning.textContent='هشدار: جمع بدهکار و بستانکار سند برابر نیست؛ عملیات خودکار مجاز نیست.';section.append(warning);}
    const table=document.createElement('div');table.className='history-table-wrap';const t=document.createElement('table');
    const thead=document.createElement('thead'),hr=document.createElement('tr');
    for(const label of ['کد حساب','عنوان حساب','طرف حساب','شرح','بدهکار','بستانکار']){const th=document.createElement('th');th.textContent=label;hr.append(th);}thead.append(hr);t.append(thead);
    const tb=document.createElement('tbody');
    for(const line of journal.lines||[]){const tr=document.createElement('tr');for(const value of [line.accountCode,line.accountTitle,line.partyName||'—',line.description||'—',money(line.debit)+' ریال',money(line.credit)+' ریال']){const td=document.createElement('td');td.textContent=value??'—';tr.append(td);}tb.append(tr);}
    t.append(tb);table.append(t);section.append(table);
    if(kind==='original'&&d.status==='Posted'){
     const action=document.createElement('button');action.type='button';action.className='history-danger';
     if(d.canSafelyCancel&&d.payments.length===0&&journal.isPosted&&journal.balanced!==false&&(journal.lines||[]).length>0){action.textContent='ابطال امن فاکتور و ثبت سند معکوس';action.addEventListener('click',()=>{close();cancelInvoice(d.id,d.number);});}
     else {action.textContent='ابطال امن در حال حاضر مجاز نیست';action.disabled=true;}
     section.append(action);
    }
    body.append(section);
   };
   renderJournal('۱. سند حسابداری اصلی فاکتور',d.originalJournal,'original');
   if(d.reversalJournal)renderJournal('۲. سند معکوس / اصلاحی',d.reversalJournal,'reversal');
   const paymentSection=document.createElement('section');paymentSection.className='history-section';
   const ph=document.createElement('h3');ph.textContent='۳. دریافت‌ها و پرداخت‌های دقیقاً متصل به این فاکتور';paymentSection.append(ph);
   if(!d.payments.length){const p=document.createElement('p');p.className='history-muted';p.textContent='هیچ دریافت یا پرداخت مستقیمی به این فاکتور متصل نیست.';paymentSection.append(p);}
   else for(const payment of d.payments){
    const card=document.createElement('div');card.className='history-payment';
    const p=document.createElement('p');p.textContent=(payment.kind==='Receipt'?'دریافت':'پرداخت')+' شماره '+payment.number+' | تاریخ: '+new Date(payment.paymentDate).toLocaleDateString('fa-IR')+' | مبلغ: '+money(payment.amount)+' ریال | '+(payment.journal?.isPosted?'سند حسابداری ثبت‌شده':'سند حسابداری ثبت نشده');card.append(p);
    if(payment.notes){const note=document.createElement('p');note.className='history-muted';note.textContent='توضیح: '+payment.notes;card.append(note);}
    if(payment.journal){const jp=document.createElement('p');jp.className='history-meta';jp.textContent='سند: '+payment.journal.documentNumber+' | '+(payment.journal.description||'');card.append(jp);
     const lines=document.createElement('ul');for(const line of payment.journal.lines||[]){const li=document.createElement('li');li.textContent=(line.accountCode||'')+' - '+(line.accountTitle||'')+' | بدهکار '+money(line.debit)+' | بستانکار '+money(line.credit);lines.append(li);}card.append(lines);}
    if(d.canManagePayments){
     const removePayment=document.createElement('button');removePayment.type='button';removePayment.className='history-danger';removePayment.textContent='حذف دریافت/پرداخت و ثبت سند معکوس';
     removePayment.addEventListener('click',()=>deletePaymentFromInvoice(payment.id,id,number,payment.number,payment.kind));
     card.append(removePayment);
    }
    paymentSection.append(card);
   }
   body.append(paymentSection);
   if(Array.isArray(d.paymentReversalJournals)&&d.paymentReversalJournals.length){
    const reversalSection=document.createElement('section');reversalSection.className='history-section';
    const rh=document.createElement('h3');rh.textContent='۴. اسناد معکوس سوابق مالی حذف‌شده';reversalSection.append(rh);
    for(const reversal of d.paymentReversalJournals){
     const card=document.createElement('div');card.className='history-payment';
     const p=document.createElement('p');p.textContent='سند معکوس: '+reversal.documentNumber+' | تاریخ: '+new Date(reversal.documentDate).toLocaleDateString('fa-IR');card.append(p);
     const description=document.createElement('p');description.className='history-meta';description.textContent=reversal.description||'ابطال دریافت/پرداخت مرتبط';card.append(description);
     const lines=document.createElement('ul');for(const line of reversal.lines||[]){const li=document.createElement('li');li.textContent=(line.accountCode||'')+' - '+(line.accountTitle||'')+' | بدهکار '+money(line.debit)+' | بستانکار '+money(line.credit);lines.append(li);}card.append(lines);
     reversalSection.append(card);
    }
    body.append(reversalSection);
   }
   const guidance=document.createElement('p');guidance.className=d.payments.length?'history-warning':'history-guidance';guidance.textContent=d.guidance;body.append(guidance);
  }catch(e){body.replaceChildren();const p=document.createElement('p');p.className='history-warning';p.textContent=e.message||'دریافت سوابق مالی ناموفق بود.';body.append(p);}
 }
 async function deletePaymentFromInvoice(paymentId,invoiceId,invoiceNumber,paymentNumber,paymentKind){
  const label=paymentKind==='Receipt'?'دریافت':'پرداخت';
  const reason=prompt('علت حذف/ابطال '+label+' شماره '+paymentNumber+' از سوابق فاکتور '+invoiceNumber+' را وارد کنید:');
  if(reason===null)return;
  if(!reason.trim()){$('message').textContent='برای حذف/ابطال دریافت یا پرداخت، واردکردن علت الزامی است.';return;}
  if(!confirm(label+' شماره '+paymentNumber+' از سوابق فاکتور خارج شود؟ سند حسابداری اصلی حفظ و یک سند معکوس ثبت می‌شود. این عملیات قابل بازگشت مستقیم نیست.'))return;
  try{
   const r=await fetch('/api/accounting/payments/'+paymentId+'/delete-with-reversal',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({reason:reason.trim()})});
   const d=await r.json();if(!r.ok)throw Error(d.message||'حذف/ابطال دریافت یا پرداخت ناموفق بود');
   $('message').textContent=d.message||'دریافت/پرداخت تعیین تکلیف شد.';
   await loadInvoices();
   await showFinancialHistory(invoiceId,invoiceNumber);
  }catch(e){$('message').textContent=e.message||'حذف/ابطال دریافت یا پرداخت ناموفق بود.';}
 }
 async function cancelInvoice(id,number){
  const reason=prompt('علت ابطال فاکتور '+number+' را وارد کنید:');
  if(reason===null)return;
  if(!reason.trim()){ $('message').textContent='برای ابطال فاکتور، واردکردن علت الزامی است.';return; }
  if(!confirm('فاکتور نهایی '+number+' ابطال شود؟ یک سند حسابداری معکوس ثبت خواهد شد. این عملیات سابقه فاکتور را حفظ می‌کند.'))return;
  try{
   const r=await fetch('/api/accounting/invoices/'+id+'/cancel',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({reason:reason.trim()})});
   const d=await r.json();
   if(!r.ok)throw Error(d.message||'ابطال فاکتور ناموفق بود');
   $('message').textContent=d.message||'فاکتور ابطال شد.';
   await loadInvoices();
  }catch(e){$('message').textContent=e.message||'ابطال فاکتور ناموفق بود.';}
 }
 async function postInvoice(id,kind,counterparty,operating,tax){if(!counterparty.value||!operating.value||(tax.required&&!tax.value)){ $('message').textContent='حساب دریافتنی/پرداختنی، درآمد/هزینه و در صورت وجود مالیات را انتخاب کنید.';return;}if(!confirm('فاکتور ثبت نهایی شود و سند حسابداری مرتبط ایجاد شود؟'))return;try{const payload={counterpartyAccountId:Number(counterparty.value),operatingAccountId:Number(operating.value),taxAccountId:tax.value?Number(tax.value):null};const r=await fetch('/api/accounting/invoices/'+id+'/post',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload)}),d=await r.json();if(!r.ok)throw Error(d.message||'ثبت نهایی ناموفق بود');$('message').textContent=d.message||'فاکتور و سند حسابداری ثبت شدند.';await loadInvoices();const settle=confirm((kind==='Purchase'?'فاکتور خرید':'فاکتور فروش')+' با موفقیت ثبت نهایی شد. آیا مایل به '+(kind==='Purchase'?'پرداخت وجه این فاکتور':'دریافت وجه این فاکتور')+' هستید؟');if(settle){const paymentKind=kind==='Purchase'?'Payment':'Receipt';window.location.assign('/Accounting/Payments?kind='+paymentKind+'&invoiceId='+encodeURIComponent(id));}}catch(e){$('message').textContent=e.message;}}
 $('addLine').addEventListener('click',()=>addPickerLine());$('kind').addEventListener('change',()=>{refreshNumberPreview();loadInvoices().catch(e=>$('message').textContent=e.message);});$('refresh').addEventListener('click',()=>loadInvoices().catch(e=>$('message').textContent=e.message));
 const pickerTemplate=$('invoiceStockPicker')||document.createElement('input');
  pickerTemplate.className='invoice-stock-picker';pickerTemplate.type='search';pickerTemplate.autocomplete='off';pickerTemplate.placeholder='شرح کالا یا خدمت — برای جست‌وجو تایپ کنید…';pickerTemplate.setAttribute('aria-label','شرح کالا یا خدمت؛ جست‌وجو و انتخاب از انبار');pickerTemplate.setAttribute('aria-controls','invoiceStockResults');pickerTemplate.setAttribute('aria-expanded','false');
  const stockResults=document.createElement('div');stockResults.id='invoiceStockResults';stockResults.className='invoice-stock-results';stockResults.setAttribute('role','listbox');stockResults.hidden=true;document.body.append(stockResults);
  let stockPicker=null;
  function positionStockResults(){if(!stockPicker?.isConnected)return;const rect=stockPicker.getBoundingClientRect(),gap=4,pad=8;const below=Math.max(0,window.innerHeight-rect.bottom-gap-pad),above=Math.max(0,rect.top-gap-pad);const openAbove=below<150&&above>below;const maxHeight=Math.max(80,Math.min(260,openAbove?above:below));stockResults.style.left=Math.max(pad,Math.min(rect.left,window.innerWidth-rect.width-pad))+'px';stockResults.style.width=Math.min(rect.width,window.innerWidth-pad*2)+'px';stockResults.style.maxHeight=maxHeight+'px';stockResults.style.top=(openAbove?Math.max(pad,rect.top-gap-maxHeight):Math.min(window.innerHeight-maxHeight-pad,rect.bottom+gap))+'px';}
  function closeStockResults(){stockResults.hidden=true;if(stockPicker)stockPicker.setAttribute('aria-expanded','false');}
  function openStockResults(input){stockPicker=input;stockPicker.setAttribute('aria-expanded','true');renderStockResults();}
  function chooseStockItem(item){if(!item||!stockPicker)return;const input=stockPicker,row=input.closest('tr');if(!row)return;row.classList.remove('invoice-stock-picker-line');row.dataset.stockItemId=item.id;input.value=item.name;input.dataset.field='description';input.setAttribute('aria-expanded','false');row.querySelector('[data-field="quantity"]').value='1';row.querySelector('[data-field="unitPrice"]').value=$('kind').value==='Purchase'?item.purchasePrice:item.salePrice;row.querySelector('[data-field="discount"]').value='0';closeStockResults();stockPicker=null;calculate();}
  function renderStockResults(){if(!stockPicker)return;const query=stockPicker.value.trim().toLocaleLowerCase();stockResults.replaceChildren();const matches=stockItems.filter(x=>x.isActive&&(!query||String(x.code||'').toLocaleLowerCase().includes(query)||String(x.name||'').toLocaleLowerCase().includes(query))).slice(0,30);if(!matches.length){const empty=document.createElement('div');empty.className='invoice-stock-empty';empty.textContent=query?'کالایی با این نام یا کد پیدا نشد.':'محصول فعالی در انبار وجود ندارد.';stockResults.append(empty);}else for(const item of matches){const button=document.createElement('button');button.type='button';button.className='invoice-stock-result';button.setAttribute('role','option');const title=document.createElement('span');title.textContent=String(item.code||'')+' - '+String(item.name||'');const detail=document.createElement('small');detail.textContent=(item.kind==='Service'?'خدمت':String(item.unit||'کالا'))+' | '+money($('kind').value==='Purchase'?item.purchasePrice:item.salePrice)+' ریال';button.append(title,detail);button.addEventListener('mousedown',event=>event.preventDefault());button.addEventListener('click',()=>chooseStockItem(item));stockResults.append(button);}stockResults.hidden=false;if(stockPicker)stockPicker.setAttribute('aria-expanded','true');positionStockResults();}
  document.addEventListener('focusin',event=>{if(event.target.matches('.invoice-stock-picker'))openStockResults(event.target);});
  document.addEventListener('click',event=>{if(event.target.matches('.invoice-stock-picker'))openStockResults(event.target);else if(!stockResults.contains(event.target)&&!event.target.closest('.invoice-stock-picker-wrap'))closeStockResults();});
  document.addEventListener('input',event=>{if(event.target.matches('.invoice-stock-picker')){stockPicker=event.target;const row=stockPicker.closest('tr');if(row&&!row.classList.contains('invoice-stock-picker-line'))row.dataset.stockItemId='';renderStockResults();}});
  document.addEventListener('keydown',event=>{if(event.target.matches('.invoice-stock-picker')&&event.key==='Escape')closeStockResults();});
  window.addEventListener('resize',()=>{if(!stockResults.hidden)positionStockResults();});
  window.addEventListener('scroll',()=>{if(!stockResults.hidden)positionStockResults();},true);$('kind').addEventListener('change',()=>{refreshNumberPreview();loadInvoices().catch(e=>$('message').textContent=e.message);});$('refresh').addEventListener('click',()=>loadInvoices().catch(e=>$('message').textContent=e.message));
 $('saveDraft').addEventListener('click',async()=>{try{const lines=[...$('lines').rows].filter(tr=>!tr.classList.contains('invoice-stock-picker-line')).map(tr=>({...Object.fromEntries([...tr.querySelectorAll('[data-field]')].map(i=>[i.dataset.field,i.type==='number'?Number(i.value):i.value.trim()])),stockItemId:tr.dataset.stockItemId?Number(tr.dataset.stockItemId):null}));if(!lines.length||lines.some(x=>!x.description||x.quantity<=0||x.unitPrice<0||x.discount<0))throw Error('حداقل یک ردیف معتبر وارد کنید؛ تعداد باید مثبت باشد.');const stockError=insufficientStockMessage(lines);if(stockError)throw Error(stockError);const payload={kind:$('kind').value,number:editingInvoiceId?$('number').value.trim():'',invoiceDate:$('invoiceDate').value,partyId:Number($('party').value),notes:$('notes').value.trim(),lines};const url=editingInvoiceId?'/api/accounting/invoices/'+editingInvoiceId:'/api/accounting/invoices';const r=await fetch(url,{method:editingInvoiceId?'PUT':'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload)}),d=await r.json();if(!r.ok)throw Error(d.message||'ذخیره فاکتور ناموفق بود');$('message').textContent=d.message||(editingInvoiceId?'پیش‌نویس فاکتور ویرایش شد.':'پیش‌نویس فاکتور ذخیره شد.');resetForm();await loadInvoices();}catch(e){$('message').textContent=e.message;}});
 addPickerLine();Promise.all([loadParties(),loadAccounts(),loadStockItems(),loadTaxRate(),refreshNumberPreview(),loadCompanyProfile()]).then(loadInvoices).catch(e=>$('message').textContent=e.message);
})();
