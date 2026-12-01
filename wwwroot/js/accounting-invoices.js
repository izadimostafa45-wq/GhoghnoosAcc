
(() => {
 // Keep invoice-page JavaScript inside this script block; shared by both Sales and Purchase routes.
 const $=id=>document.getElementById(id), money=n=>Number(n||0).toLocaleString('fa-IR',{maximumFractionDigits:2}); let accounts=[],stockItems=[],editingInvoiceId=null;
 const requestedKind=new URLSearchParams(window.location.search).get('kind');
 if(requestedKind==='Sales'||requestedKind==='Purchase') { $('kind').value=requestedKind; $('kind').disabled=true; }
 $('kind').addEventListener('change',()=>{ $('kind').disabled=false; for(const tr of $('lines').rows){const item=stockItems.find(x=>x.id===Number(tr.dataset.stockItemId));const price=tr.querySelector('[data-field="unitPrice"]');if(item&&price)price.value=$('kind').value==='Purchase'?item.purchasePrice:item.salePrice;} calculate(); });
 const today=new Date(); $('invoiceDate').value=new Date(today.getTime()-today.getTimezoneOffset()*60000).toISOString().slice(0,10);
 function ensureStockPickerStyles(){
  if($('invoice-stock-picker-styles'))return;
  const style=document.createElement('style');style.id='invoice-stock-picker-styles';
  style.textContent=`
   .invoice-product-picker{position:relative;width:100%;min-width:180px}
   .invoice-product-picker>[data-field="description"]{width:100%;box-sizing:border-box}
   .invoice-product-menu{position:absolute;top:calc(100% + 2px);right:0;left:0;z-index:1000;background:#fff;border:1px solid #cbd5e1;border-radius:9px;box-shadow:0 12px 30px rgba(15,23,42,.18);padding:7px;min-width:260px;color:#0f172a}
   .invoice-product-search{width:100%;box-sizing:border-box;padding:9px 10px;border:1px solid #93c5fd;border-radius:7px;outline:none;margin-bottom:6px}
   .invoice-product-options{max-height:230px;overflow-y:auto;overscroll-behavior:contain}
   .invoice-product-option{display:flex;width:100%;align-items:center;justify-content:space-between;gap:8px;text-align:right;padding:9px 8px;border:0;border-radius:6px;background:transparent;color:inherit;cursor:pointer;font:inherit}
   .invoice-product-option:hover,.invoice-product-option:focus{background:#eff6ff;outline:none}
   .invoice-product-option small{color:#64748b;white-space:nowrap}
   .invoice-product-empty{padding:12px 8px;color:#64748b;text-align:center;font-size:.9em}
   .invoice-product-picker-open{position:relative;z-index:1001}
  `;
  document.head.append(style);
 }
 function addLine(line={description:'',quantity:1,unitPrice:0,discount:0,taxRate:0}) {
   ensureStockPickerStyles();
   const tr=document.createElement('tr');
   tr.dataset.stockItemId=line.stockItemId||'';
   const fields=[['description','text',line.description,200],['quantity','number',line.quantity,''],['unitPrice','number',line.unitPrice,''],['discount','number',line.discount||0,''],['taxRate','number',line.taxRate,'']];
   for(const [key,type,value,max] of fields){
    const td=document.createElement('td'),input=document.createElement('input');
    input.dataset.field=key;input.type=type;input.value=value??'';input.required=key==='description';
    if(type==='number'){input.min='0';input.step=key==='quantity'?'0.001':'0.01';}
    if(max)input.maxLength=max;
    input.addEventListener('input',()=>{
     if(key==='description'){
      const selected=stockItems.find(x=>x.id===Number(tr.dataset.stockItemId));
      if(selected&&input.value!==selected.name)tr.dataset.stockItemId='';
     }
     calculate();
    });
    if(key==='description'){
     const wrapper=document.createElement('div');wrapper.className='invoice-product-picker';
     const menu=document.createElement('div');menu.className='invoice-product-menu';menu.hidden=true;
     const search=document.createElement('input');search.type='search';search.className='invoice-product-search';search.placeholder='جست‌وجو در کالاها و خدمات…';search.setAttribute('aria-label','جست‌وجوی کالا یا خدمت');search.autocomplete='off';
     const options=document.createElement('div');options.className='invoice-product-options';options.setAttribute('role','listbox');
     const renderOptions=()=>{
      const query=search.value.trim().toLocaleLowerCase();
      const matches=stockItems.filter(item=>item.isActive&&(!query||[item.code,item.name,item.barcode,item.category,item.unit].some(v=>String(v||'').toLocaleLowerCase().includes(query))));
      options.replaceChildren();
      if(!matches.length){const empty=document.createElement('div');empty.className='invoice-product-empty';empty.textContent='محصول یا خدمتی پیدا نشد.';options.append(empty);return;}
      for(const item of matches){
       const option=document.createElement('button');option.type='button';option.className='invoice-product-option';option.setAttribute('role','option');
       const label=document.createElement('span');label.textContent=item.name;
       const detail=document.createElement('small');detail.textContent=(item.code?item.code+' · ':'')+(item.kind==='Service'?'خدمت':(item.unit||'کالا'));
       option.append(label,detail);
       option.addEventListener('mousedown',event=>event.preventDefault());
       option.addEventListener('click',()=>{
        input.value=item.name;tr.dataset.stockItemId=String(item.id);
        const priceInput=tr.querySelector('[data-field="unitPrice"]');
        if(priceInput)priceInput.value=$('kind').value==='Purchase'?item.purchasePrice:item.salePrice;
        menu.hidden=true;wrapper.classList.remove('invoice-product-picker-open');search.value='';calculate();input.focus();
       });
       options.append(option);
      }
     };
     const outsideClick=event=>{if(!wrapper.contains(event.target))closeMenu();};
     const openMenu=()=>{
      menu.hidden=false;wrapper.classList.add('invoice-product-picker-open');search.value='';renderOptions();
      document.addEventListener('mousedown',outsideClick);
      requestAnimationFrame(()=>search.focus());
     };
     const closeMenu=()=>{menu.hidden=true;wrapper.classList.remove('invoice-product-picker-open');document.removeEventListener('mousedown',outsideClick);};
     search.addEventListener('input',renderOptions);
     search.addEventListener('keydown',event=>{
      if(event.key==='Escape'){event.preventDefault();closeMenu();input.focus();}
      else if(event.key==='Enter'){event.preventDefault();const first=options.querySelector('button');if(first)first.click();}
     });
     input.addEventListener('click',openMenu);
     input.addEventListener('focus',()=>{});
     input.addEventListener('keydown',event=>{if(event.key==='ArrowDown'){event.preventDefault();openMenu();}});
     menu.append(search,options);wrapper.append(input,menu);td.append(wrapper);
    }else{td.append(input);}
    tr.append(td);
   }
   const amount=document.createElement('td');amount.className='line-total';amount.textContent='۰';tr.append(amount);
   const action=document.createElement('td'),remove=document.createElement('button');remove.type='button';remove.className='secondary';remove.textContent='حذف';remove.addEventListener('click',()=>{tr.remove();calculate();});action.append(remove);tr.append(action);$('lines').append(tr);calculate();
 }
 function calculate(){let subtotal=0,tax=0;for(const tr of $('lines').rows){const get=k=>tr.querySelector('[data-field="'+k+'"]').value;const gross=Math.max(0,Number(get('quantity'))||0)*Math.max(0,Number(get('unitPrice'))||0);const discount=Math.min(gross,Math.max(0,Number(get('discount'))||0));const base=gross-discount;const t=base*Math.max(0,Number(get('taxRate'))||0)/100;subtotal+=base;tax+=t;tr.querySelector('.line-total').textContent=money(base+t);} $('subtotal').textContent=money(subtotal)+' ریال';$('tax').textContent=money(tax)+' ریال';$('total').textContent=money(subtotal+tax)+' ریال';}
 async function loadParties(){const r=await fetch('/api/accounting/parties'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری اشخاص ناموفق بود');$('party').replaceChildren(new Option('انتخاب طرف حساب',''));for(const p of data.filter(x=>x.isActive))$('party').add(new Option(p.name,p.id));}
 async function loadStockItems(){const r=await fetch('/api/accounting/inventory/items'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری فهرست کالاها ناموفق بود');stockItems=data;}
 async function loadAccounts(){const r=await fetch('/api/accounting/accounts'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری حساب‌ها ناموفق بود');accounts=data.filter(x=>x.isActive);}
 function accountSelect(type,placeholder){const select=document.createElement('select');select.required=true;select.append(new Option(placeholder,''));for(const a of accounts.filter(x=>x.type===type).sort((a,b)=>a.code.localeCompare(b.code)))select.append(new Option(a.code+' - '+a.title,a.id));select.setAttribute('aria-label',placeholder);select.style.maxWidth='230px';select.style.margin='3px';return select;}
 async function loadInvoices(){const r=await fetch('/api/accounting/invoices'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری فاکتورها ناموفق بود');const selectedKind=$('kind').value;const filteredData=data.filter(x=>x.kind===selectedKind);const body=$('invoiceRows');body.replaceChildren();for(const x of filteredData){const tr=document.createElement('tr');for(const v of [x.number,x.kind==='Sales'?'فروش':'خرید',new Date(x.invoiceDate).toLocaleDateString('fa-IR'),x.partyName,money(x.total)+' ریال',money(x.amountPaid)+' ریال',money(x.remaining)+' ریال',x.status==='Posted'?'ثبت نهایی':x.status==='Cancelled'?'ابطال‌شده':'پیش‌نویس']){const td=document.createElement('td');td.textContent=v;tr.append(td);}const td=document.createElement('td');const menu=document.createElement('div');menu.className='invoice-menu';const menuTrigger=document.createElement('button');menuTrigger.type='button';menuTrigger.className='invoice-menu-trigger';menuTrigger.textContent='⋮';menuTrigger.title='عملیات فاکتور';menuTrigger.setAttribute('aria-label','عملیات فاکتور '+x.number);menuTrigger.setAttribute('aria-haspopup','true');const menuPop=document.createElement('div');menuPop.className='invoice-menu-pop';const printAction=document.createElement('button');printAction.type='button';printAction.innerHTML='<span class="menu-icon">▤</span><span>چاپ فاکتور مشتری</span>';printAction.addEventListener('click',()=>printInvoice(x.id,x));menuPop.append(printAction);if(x.status==='Draft'){const removeDraft=document.createElement('button');removeDraft.type='button';removeDraft.innerHTML='<span class="menu-icon">⌫</span><span>حذف پیش‌نویس</span>';removeDraft.addEventListener('click',()=>deleteInvoice(x.id,x.number));menuPop.append(removeDraft);}else if(x.status==='Posted'||x.status==='Cancelled'){const historyAction=document.createElement('button');historyAction.type='button';historyAction.innerHTML='<span class="menu-icon">▤</span><span>سوابق مالی فاکتور</span>';historyAction.addEventListener('click',()=>showFinancialHistory(x.id,x.number));menuPop.append(historyAction);/* Final invoices are cancelled only from the financial-history window after linked transactions are resolved. */}menu.append(menuTrigger,menuPop);const positionMenu=()=>{menuPop.classList.remove('opens-left');const rect=menuTrigger.getBoundingClientRect();if(rect.left+210>window.innerWidth-8)menuPop.classList.add('opens-left');};menu.addEventListener('mouseenter',positionMenu);menu.addEventListener('focusin',positionMenu);td.append(menu);if(x.status==='Draft'){const edit=document.createElement('button');edit.className='secondary';edit.textContent='ویرایش';edit.addEventListener('click',()=>editInvoice(x.id));td.append(edit);const counterparty=accountSelect(x.kind==='Sales'?'Asset':'Liability',x.kind==='Sales'?'حساب دریافتنی':'حساب پرداختنی');const operating=accountSelect(x.kind==='Sales'?'Revenue':'Expense',x.kind==='Sales'?'حساب درآمد':'حساب هزینه');const tax=accountSelect(x.kind==='Sales'?'Liability':'Asset','حساب مالیات (در صورت نیاز)');tax.required=Number(x.taxTotal)>0;if(Number(x.taxTotal)===0)tax.append(new Option('بدون مالیات',''));const b=document.createElement('button');b.textContent='ثبت نهایی و صدور سند';b.addEventListener('click',()=>postInvoice(x.id,x.kind,counterparty,operating,tax));td.append(counterparty,operating);if(Number(x.taxTotal)>0)td.append(tax);td.append(b);}tr.append(td);body.append(tr);}if(!filteredData.length){const tr=document.createElement('tr'),td=document.createElement('td');td.colSpan=9;td.textContent=data.length?'برای این نوع فاکتور موردی ثبت نشده است.':'هنوز فاکتوری ثبت نشده است.';tr.append(td);body.append(tr);}}
 async function printInvoice(id, summary) {
  try {
    const response = await fetch('/api/accounting/invoices/' + id);
    const data = await response.json();
    if (!response.ok) throw Error(data.message || 'دریافت جزئیات فاکتور برای چاپ ناموفق بود');
    if (!window.GhoghnoosPrint || typeof window.GhoghnoosPrint.printDocument !== 'function') {
      throw Error('مرکز چاپ بارگذاری نشده است. صفحه را بازخوانی کنید.');
    }

    const kind = data.kind || summary.kind;
    const lines = Array.isArray(data.lines) ? data.lines : [];
    let subtotal = 0, taxTotal = 0, discountTotal = 0;
    const rows = lines.map((line, index) => {
      const quantity = Number(line.quantity) || 0;
      const unitPrice = Number(line.unitPrice) || 0;
      const gross = quantity * unitPrice;
      const discount = Math.min(gross, Math.max(0, Number(line.discount) || 0));
      const taxable = gross - discount;
      const tax = taxable * Math.max(0, Number(line.taxRate) || 0) / 100;
      const lineTotal = taxable + tax;
      subtotal += taxable;
      taxTotal += tax;
      discountTotal += discount;
      return [
        (index + 1).toLocaleString('fa-IR'),
        line.description || '—',
        quantity.toLocaleString('fa-IR'),
        unitPrice.toLocaleString('fa-IR'),
        discount.toLocaleString('fa-IR'),
        (Number(line.taxRate) || 0).toLocaleString('fa-IR') + '٪',
        lineTotal.toLocaleString('fa-IR', { maximumFractionDigits: 2 })
      ];
    });

    const total = Number(data.total ?? summary.total ?? subtotal + taxTotal) || 0;
    const invoiceDate = new Date(data.invoiceDate || summary.invoiceDate);
    const dateText = Number.isNaN(invoiceDate.getTime()) ? '—' : invoiceDate.toLocaleDateString('fa-IR');
    const paid = Number(data.amountPaid ?? summary.amountPaid) || 0;
    const remaining = Number(data.remaining ?? summary.remaining ?? (total - paid)) || 0;
    const party = data.partyName || summary.partyName || $('party').selectedOptions[0]?.textContent || '—';
    const isPurchase = kind === 'Purchase';
    const title = isPurchase ? 'فاکتور خرید' : 'فاکتور فروش';

    window.GhoghnoosPrint.printDocument({
      theme: 'invoice-premium',
      title,
      subtitle: 'سامانه حسابداری و مدیریت مالی',
      number: data.number || summary.number || '—',
      metadata: [
        { label: 'تاریخ صدور', value: dateText },
        { label: isPurchase ? 'تأمین‌کننده' : 'مشتری', value: party }
      ],
      table: {
        headers: ['ردیف', 'شرح کالا یا خدمت', 'تعداد', 'قیمت واحد (ریال)', 'تخفیف (ریال)', 'مالیات', 'مبلغ نهایی (ریال)'],
        rows
      },
      totals: [
        { label: 'جمع پس از تخفیف (ریال)', value: subtotal.toLocaleString('fa-IR', { maximumFractionDigits: 2 }) },
        { label: 'مجموع تخفیف (ریال)', value: discountTotal.toLocaleString('fa-IR', { maximumFractionDigits: 2 }) },
        { label: 'مالیات و عوارض (ریال)', value: taxTotal.toLocaleString('fa-IR', { maximumFractionDigits: 2 }) },
        { label: 'مبلغ نهایی (ریال)', value: total.toLocaleString('fa-IR', { maximumFractionDigits: 2 }), emphasis: true },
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
function resetForm(){editingInvoiceId=null;$('kind').disabled=false;$('number').value='';$('notes').value='';$('lines').replaceChildren();addLine();$('saveDraft').textContent='ذخیره پیش‌نویس';const cancel=$('cancelEdit');if(cancel)cancel.remove();}
 async function editInvoice(id){try{const r=await fetch('/api/accounting/invoices/'+id),d=await r.json();if(!r.ok)throw Error(d.message||'دریافت فاکتور ناموفق بود');editingInvoiceId=id;$('kind').value=d.kind;$('kind').disabled=true;$('number').value=d.number;$('invoiceDate').value=new Date(d.invoiceDate).toISOString().slice(0,10);$('party').value=String(d.partyId);$('notes').value=d.notes||'';$('lines').replaceChildren();for(const line of d.lines)addLine(line);$('saveDraft').textContent='ذخیره تغییرات';if(!$('cancelEdit')){const b=document.createElement('button');b.id='cancelEdit';b.type='button';b.className='secondary';b.textContent='لغو ویرایش';b.addEventListener('click',resetForm);$('saveDraft').after(b);}window.scrollTo({top:0,behavior:'smooth'});$('message').textContent='در حال ویرایش پیش‌نویس شماره '+d.number;}catch(e){$('message').textContent=e.message;}}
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
 $('addLine').addEventListener('click',()=>addLine());$('kind').addEventListener('change',()=>loadInvoices().catch(e=>$('message').textContent=e.message));$('refresh').addEventListener('click',()=>loadInvoices().catch(e=>$('message').textContent=e.message));
 $('saveDraft').addEventListener('click',async()=>{try{const lines=[...$('lines').rows].map(tr=>({...Object.fromEntries([...tr.querySelectorAll('[data-field]')].map(i=>[i.dataset.field,i.type==='number'?Number(i.value):i.value.trim()])),stockItemId:tr.dataset.stockItemId?Number(tr.dataset.stockItemId):null}));if(!lines.length||lines.some(x=>!x.description||x.quantity<=0||x.unitPrice<0||x.discount<0||x.taxRate<0))throw Error('حداقل یک ردیف معتبر وارد کنید؛ تعداد باید مثبت باشد.');const payload={kind:$('kind').value,number:$('number').value.trim(),invoiceDate:$('invoiceDate').value,partyId:Number($('party').value),notes:$('notes').value.trim(),lines};const url=editingInvoiceId?'/api/accounting/invoices/'+editingInvoiceId:'/api/accounting/invoices';const r=await fetch(url,{method:editingInvoiceId?'PUT':'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload)}),d=await r.json();if(!r.ok)throw Error(d.message||'ذخیره فاکتور ناموفق بود');$('message').textContent=d.message||(editingInvoiceId?'پیش‌نویس فاکتور ویرایش شد.':'پیش‌نویس فاکتور ذخیره شد.');resetForm();await loadInvoices();}catch(e){$('message').textContent=e.message;}});
 addLine();Promise.all([loadParties(),loadAccounts(),loadStockItems()]).then(loadInvoices).catch(e=>$('message').textContent=e.message);
})();
