
(() => {
 // Keep invoice-page JavaScript inside this script block; shared by both Sales and Purchase routes.
 const $=id=>document.getElementById(id), money=n=>Number(n||0).toLocaleString('fa-IR',{maximumFractionDigits:2}); let accounts=[],stockItems=[],parties=[],editingInvoiceId=null,companyTaxRate=10;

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


 function installPartyDropdown(select){
  if(!select||select.dataset.searchDropdown==='1')return;
  select.dataset.searchDropdown='1';
  const wrap=document.createElement('div');wrap.style.cssText='position:relative;width:100%;min-width:0;';
  const trigger=document.createElement('button');trigger.type='button';trigger.style.cssText='width:100%;min-width:0;text-align:right;padding:10px;border:1px solid #d9e3ef;border-radius:8px;background:#fff;color:#20334b;font:inherit;font-size:12px;cursor:pointer;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;';
  trigger.setAttribute('aria-haspopup','listbox');trigger.setAttribute('aria-expanded','false');
  const popup=document.createElement('div');popup.style.cssText='display:none;position:fixed;z-index:2147483000;left:0;top:0;width:280px;max-height:calc(100vh - 16px);overflow:auto;background:#fff;border:1px solid #cbd9e8;border-radius:9px;box-shadow:0 8px 24px rgba(20,45,75,.16);padding:7px;box-sizing:border-box;';
  const search=document.createElement('input');search.type='search';search.placeholder='جست‌وجوی نام مشتری...';search.autocomplete='off';search.style.cssText='box-sizing:border-box;width:100%;padding:9px;border:1px solid #d9e3ef;border-radius:7px;font:inherit;font-size:12px;margin-bottom:6px;';
  const list=document.createElement('div');list.style.cssText='max-height:230px;overflow:auto;';list.setAttribute('role','listbox');
  popup.append(search,list);select.parentNode.insertBefore(wrap,select);wrap.append(trigger,popup);select.style.display='none';
  const sync=()=>{const option=select.selectedOptions[0];trigger.textContent=option&&option.value?option.textContent:'انتخاب طرف حساب';};
  const render=()=>{list.replaceChildren();const term=search.value.trim().toLocaleLowerCase();let count=0;for(const option of select.options){if(!option.value)continue;if(term&&!option.textContent.toLocaleLowerCase().includes(term))continue;const item=document.createElement('button');item.type='button';item.textContent=option.textContent;item.style.cssText='display:block;width:100%;text-align:right;padding:9px 8px;border:0;border-radius:6px;background:#fff;color:#20334b;font:inherit;font-size:12px;cursor:pointer;';item.setAttribute('role','option');item.addEventListener('mouseenter',()=>item.style.background='#edf5ff');item.addEventListener('mouseleave',()=>item.style.background='#fff');item.addEventListener('click',()=>{select.value=option.value;select.dispatchEvent(new Event('change',{bubbles:true}));sync();close();trigger.focus();});list.append(item);count++;}if(!count){const empty=document.createElement('div');empty.textContent='موردی پیدا نشد';empty.style.cssText='padding:10px;color:#74859a;font-size:12px;';list.append(empty);}};
  const close=()=>{popup.style.display='none';trigger.setAttribute('aria-expanded','false');};
  const open=()=>{sync();popup.style.display='block';trigger.setAttribute('aria-expanded','true');search.value='';render();const rect=trigger.getBoundingClientRect();const gapBelow=window.innerHeight-rect.bottom-8;const maxPopupHeight=Math.max(120,Math.min(320,gapBelow>=170?gapBelow:rect.top-8));popup.style.maxHeight=maxPopupHeight+'px';popup.style.width=rect.width+'px';popup.style.left=Math.max(8,Math.min(rect.left,window.innerWidth-rect.width-8))+'px';popup.style.top=(gapBelow>=170?Math.min(window.innerHeight-maxPopupHeight-8,rect.bottom+3):Math.max(8,rect.top-maxPopupHeight-3))+'px';list.style.maxHeight=Math.max(60,maxPopupHeight-search.offsetHeight-28)+'px';search.focus();};
  trigger.addEventListener('click',()=>popup.style.display==='block'?close():open());
  search.addEventListener('input',render);
  search.addEventListener('keydown',e=>{if(e.key==='Escape'){close();trigger.focus();}else if(e.key==='Enter'){e.preventDefault();const first=list.querySelector('button');if(first)first.click();}});
  document.addEventListener('click',e=>{if(!wrap.contains(e.target)&&!popup.contains(e.target))close();});
  select.addEventListener('change',sync);select.refreshSearchDropdown=sync;sync();
 }

 const requestedKind=new URLSearchParams(window.location.search).get('kind');
 installPartyDropdown($('party'));
 if(requestedKind==='Sales'||requestedKind==='Purchase') { $('kind').value=requestedKind; $('kind').disabled=true; }
 $('party').addEventListener('change',updateOfficialInvoiceHint);
 $('kind').addEventListener('change',()=>{ $('kind').disabled=false; for(const tr of $('lines').rows){const item=stockItems.find(x=>x.id===Number(tr.dataset.stockItemId));const price=tr.querySelector('[data-field="unitPrice"]');if(item&&price)price.value=$('kind').value==='Purchase'?item.purchasePrice:item.salePrice;} calculate(); });
 const today=new Date(); $('invoiceDate').value=new Date(today.getTime()-today.getTimezoneOffset()*60000).toISOString().slice(0,10);
 function installStockDropdown(input,picker,tr){
  if(!input||!picker)return;
  const wrap=document.createElement('div');wrap.style.cssText='position:relative;width:100%;min-width:0;';
  const trigger=document.createElement('button');trigger.type='button';trigger.style.cssText='width:100%;min-width:0;text-align:right;padding:10px;border:1px solid #d9e3ef;border-radius:8px;background:#fff;color:#20334b;font:inherit;font-size:12px;cursor:pointer;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;';
  trigger.setAttribute('aria-haspopup','listbox');trigger.setAttribute('aria-expanded','false');
  const popup=document.createElement('div');popup.style.cssText='display:none;position:fixed;z-index:2147483647;left:8px;top:8px;width:280px;max-height:calc(100vh - 16px);overflow:auto;background:#fff;border:1px solid #cbd9e8;border-radius:9px;box-shadow:0 8px 24px rgba(20,45,75,.16);padding:7px;box-sizing:border-box;';
  const search=document.createElement('input');search.type='search';search.placeholder='جست‌وجوی کالا یا خدمت...';search.autocomplete='off';search.maxLength=200;search.style.cssText='box-sizing:border-box;width:100%;padding:9px;border:1px solid #d9e3ef;border-radius:7px;font:inherit;font-size:12px;margin-bottom:6px;';
  const list=document.createElement('div');list.style.cssText='max-height:230px;overflow:auto;';list.setAttribute('role','listbox');
  popup.append(search,list);wrap.append(trigger);document.body.append(popup);picker.parentNode.insertBefore(wrap,picker);picker.style.display='none';input.style.display='none';
  const sync=()=>{trigger.textContent=input.value.trim()||'جست‌وجو و انتخاب کالا یا خدمت';};
  const close=()=>{popup.style.display='none';trigger.setAttribute('aria-expanded','false');};
  const choose=item=>{picker.value=item?String(item.id):'';tr.dataset.stockItemId=item?String(item.id):'';if(item){input.value=item.name;input.dispatchEvent(new Event('input',{bubbles:true}));const priceInput=tr.querySelector('[data-field="unitPrice"]');if(priceInput)priceInput.value=$('kind').value==='Purchase'?item.purchasePrice:item.salePrice;}sync();calculate();close();trigger.focus();};
  const render=()=>{list.replaceChildren();const term=search.value.trim().toLocaleLowerCase();let count=0;for(const item of stockItems.filter(x=>x.isActive)){const label=item.code+' - '+item.name+' ('+(item.kind==='Service'?'خدمت':item.unit)+')';if(term&&!label.toLocaleLowerCase().includes(term))continue;const option=document.createElement('button');option.type='button';option.textContent=label;option.style.cssText='display:block;width:100%;text-align:right;padding:9px 8px;border:0;border-radius:6px;background:#fff;color:#20334b;font:inherit;font-size:12px;cursor:pointer;';option.setAttribute('role','option');option.addEventListener('mouseenter',()=>option.style.background='#edf5ff');option.addEventListener('mouseleave',()=>option.style.background='#fff');option.addEventListener('click',()=>choose(item));list.append(option);count++;}if(!count){const empty=document.createElement('div');empty.textContent='موردی پیدا نشد؛ برای شرح دلخواه Enter بزنید.';empty.style.cssText='padding:10px;color:#74859a;font-size:12px;';list.append(empty);}};
  const open=()=>{sync();search.value='';render();const rect=trigger.getBoundingClientRect();const gapBelow=window.innerHeight-rect.bottom-8;const available=gapBelow>=170?gapBelow:rect.top-8;const height=Math.max(120,Math.min(320,available));popup.style.maxHeight=height+'px';popup.style.width=Math.min(rect.width,window.innerWidth-16)+'px';popup.style.left=Math.max(8,Math.min(rect.left,window.innerWidth-popup.offsetWidth-8))+'px';popup.style.top=(gapBelow>=170?Math.min(window.innerHeight-height-8,rect.bottom+3):Math.max(8,rect.top-height-3))+'px';list.style.maxHeight=Math.max(60,height-search.offsetHeight-28)+'px';popup.style.display='block';trigger.setAttribute('aria-expanded','true');search.focus();}
  trigger.addEventListener('click',()=>popup.style.display==='block'?close():open());
  search.addEventListener('input',render);
  search.addEventListener('keydown',e=>{if(e.key==='Escape'){close();trigger.focus();}else if(e.key==='Enter'){e.preventDefault();const first=list.querySelector('button');if(first)first.click();else if(search.value.trim()){input.value=search.value.trim();picker.value='';tr.dataset.stockItemId='';sync();calculate();close();trigger.focus();}}});
  document.addEventListener('click',e=>{if(!wrap.contains(e.target))close();});
  input.addEventListener('input',sync);sync();
 }

 function addLine(line={description:'',quantity:1,unitPrice:0,discount:0,taxRate:0}) {
   const tr=document.createElement('tr');
   const fields=[['description','text',line.description,200],['quantity','number',line.quantity,''],['unitPrice','number',line.unitPrice,''],['discount','number',line.discount||0,'']];
   for(const [key,type,value,max] of fields){const td=document.createElement('td'),input=document.createElement('input');input.dataset.field=key;input.type=type;input.value=value;input.required=key==='description';if(type==='number'){input.min='0';input.step=key==='quantity'?'0.001':'0.01';}if(max)input.maxLength=max;input.addEventListener('input',calculate);if(key==='quantity'){const stockWrap=document.createElement('div');stockWrap.className='invoice-quantity-stock-wrap';const stockBadge=document.createElement('span');stockBadge.className='invoice-quantity-stock-badge';stockBadge.setAttribute('role','status');stockBadge.setAttribute('aria-label','موجودی قابل استفاده');stockBadge.textContent='—';stockWrap.append(stockBadge,input);td.append(stockWrap);}else if(key==='description'){const picker=document.createElement('select');picker.className='invoice-stock-picker';picker.setAttribute('aria-label','انتخاب کالا یا خدمت از انبار');picker.append(new Option('انتخاب کالا یا خدمت از فهرست…',''));for(const item of stockItems.filter(x=>x.isActive))picker.append(new Option(item.code+' - '+item.name+' ('+(item.kind==='Service'?'خدمت':item.unit)+')',item.id));picker.value=line.stockItemId?String(line.stockItemId):'';tr.dataset.stockItemId=line.stockItemId||'';picker.addEventListener('change',()=>{const item=stockItems.find(x=>x.id===Number(picker.value));tr.dataset.stockItemId=item?String(item.id):'';if(item){input.value=item.name;input.dispatchEvent(new Event('input',{bubbles:true}));const priceInput=tr.querySelector('[data-field="unitPrice"]');if(priceInput)priceInput.value=$('kind').value==='Purchase'?item.purchasePrice:item.salePrice;}calculate();});td.append(picker);td.append(input);installStockDropdown(input,picker,tr);}else td.append(input);tr.append(td);}
   const amount=document.createElement('td');amount.className='line-total';amount.textContent='۰';tr.append(amount);
   const action=document.createElement('td'),remove=document.createElement('button');remove.type='button';remove.className='secondary';remove.textContent='حذف';remove.addEventListener('click',()=>{tr.remove();calculate();});action.append(remove);tr.append(action);$('lines').append(tr);calculate();
 }
 function updateStockAvailability(){const rows=[...$('lines').rows];let hasInsufficientStock=false;for(const tr of rows){const quantityInput=tr.querySelector('[data-field="quantity"]');const badge=tr.querySelector('.invoice-quantity-stock-badge');if(!quantityInput||!badge)continue;const itemId=Number(tr.dataset.stockItemId)||0;const item=stockItems.find(x=>x.id===itemId);const isSales=$('kind').value==='Sales';if(!isSales||!item||item.kind==='Service'){badge.textContent='—';badge.classList.remove('is-insufficient');badge.title=isSales?'برای خدمت موجودی انبار محاسبه نمی‌شود.':'کنترل موجودی فقط در فاکتور فروش انجام می‌شود.';continue;}const otherRequested=rows.reduce((sum,other)=>other===tr?sum:(Number(other.dataset.stockItemId)===itemId?sum+Math.max(0,Number(other.querySelector('[data-field="quantity"]')?.value)||0):sum),0);const available=(Number(item.stock)||0)-otherRequested;const requested=Math.max(0,Number(quantityInput.value)||0);const insufficient=requested>available+0.0000001;badge.textContent=money(available);badge.title='موجودی قابل استفاده برای این ردیف: '+money(available)+' '+(item.unit||'');badge.classList.toggle('is-insufficient',insufficient);badge.setAttribute('aria-label','موجودی قابل استفاده: '+money(available));if(insufficient)hasInsufficientStock=true;}const save=$('saveDraft');if(save){save.disabled=hasInsufficientStock;save.title=hasInsufficientStock?'تعداد واردشده از موجودی قابل استفاده انبار بیشتر است.':'ذخیره پیش‌نویس';save.setAttribute('aria-disabled',String(hasInsufficientStock));}return hasInsufficientStock;}
 function calculate(){let subtotal=0;for(const tr of $('lines').rows){const get=k=>tr.querySelector('[data-field="'+k+'"]').value;const gross=Math.max(0,Number(get('quantity'))||0)*Math.max(0,Number(get('unitPrice'))||0);const discount=Math.min(gross,Math.max(0,Number(get('discount'))||0));const base=gross-discount;subtotal+=base;tr.querySelector('.line-total').textContent=money(base);}const party=parties.find(x=>x.id===Number($('party').value));const tax=party?.wantsOfficialInvoice?Math.round((subtotal*companyTaxRate/100)*100)/100:0;$('subtotal').textContent=money(subtotal)+' ریال';$('tax').textContent=money(tax)+' ریال'+(party?.wantsOfficialInvoice?' ('+money(companyTaxRate)+'٪)':'');$('total').textContent=money(subtotal+tax)+' ریال';updateStockAvailability();}
 function updateOfficialInvoiceHint(){const p=parties.find(x=>x.id===Number($('party').value));const hint=$('officialInvoiceHint');if(!hint)return;hint.textContent=!p?'ابتدا طرف حساب را انتخاب کنید.':p.wantsOfficialInvoice?'این فاکتور رسمی است؛ مالیات '+money(companyTaxRate)+'٪ به مبلغ نهایی افزوده می‌شود.':'این فاکتور غیررسمی است؛ مالیات به مبلغ نهایی افزوده نمی‌شود.';hint.style.background=p?.wantsOfficialInvoice?'#eff8f2':'#f6faff';hint.style.borderColor=p?.wantsOfficialInvoice?'#c7e7d2':'#dbe9f8';calculate();}
 async function loadParties(){const r=await fetch('/api/accounting/parties'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری اشخاص ناموفق بود');parties=data.filter(x=>x.isActive);$('party').replaceChildren(new Option('انتخاب طرف حساب',''));for(const p of parties)$('party').add(new Option(p.name,p.id));updateOfficialInvoiceHint();}
 async function loadStockItems(){const r=await fetch('/api/accounting/inventory/items'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری فهرست کالاها ناموفق بود');stockItems=data;for(const tr of $('lines').rows){const picker=tr.querySelector('.invoice-stock-picker');if(!picker)continue;const selected=tr.dataset.stockItemId||'';picker.replaceChildren(new Option('انتخاب کالا یا خدمت از فهرست…',''));for(const item of stockItems.filter(x=>x.isActive))picker.append(new Option(item.code+' - '+item.name+' ('+(item.kind==='Service'?'خدمت':item.unit)+')',item.id));picker.value=selected;}}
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
 let bulkInvoicePrintMode=false, bulkInvoiceKind=$('kind').value;const selectedInvoicesForPrint=new Map();
 async function loadInvoices(){const r=await fetch('/api/accounting/invoices'),data=await r.json();if(!r.ok)throw Error(data.message||'بارگذاری فاکتورها ناموفق بود');const selectedKind=$('kind').value;if(selectedKind!==bulkInvoiceKind){selectedInvoicesForPrint.clear();bulkInvoiceKind=selectedKind;updateBulkInvoicePrintUi();}const filteredData=data.filter(x=>x.kind===selectedKind);const body=$('invoiceRows');body.replaceChildren();for(const x of filteredData){const tr=document.createElement('tr');tr.dataset.invoiceListItem='true';const selectionCell=document.createElement('td');selectionCell.className='bulk-print-column';const selectionBox=document.createElement('input');selectionBox.type='checkbox';selectionBox.className='bulk-invoice-checkbox';selectionBox.checked=selectedInvoicesForPrint.has(String(x.id));selectionBox.setAttribute('aria-label','انتخاب فاکتور '+x.number);selectionBox.addEventListener('change',()=>{if(selectionBox.checked)selectedInvoicesForPrint.set(String(x.id),x);else selectedInvoicesForPrint.delete(String(x.id));updateBulkInvoicePrintUi();});selectionCell.append(selectionBox);tr.append(selectionCell);for(const v of [x.number,x.kind==='Sales'?'فروش':'خرید',new Date(x.invoiceDate).toLocaleDateString('fa-IR'),x.partyName,money(x.total)+' ریال',money(x.amountPaid)+' ریال',money(x.remaining)+' ریال',x.status==='Posted'?'ثبت نهایی':x.status==='Cancelled'?'ابطال‌شده':'پیش‌نویس']){const td=document.createElement('td');td.textContent=v;tr.append(td);}const td=document.createElement('td');const menu=document.createElement('div');menu.className='invoice-menu';const menuTrigger=document.createElement('button');menuTrigger.type='button';menuTrigger.className='invoice-menu-trigger';menuTrigger.textContent='⋮';menuTrigger.title='عملیات فاکتور';menuTrigger.setAttribute('aria-label','عملیات فاکتور '+x.number);menuTrigger.setAttribute('aria-haspopup','true');const menuPop=document.createElement('div');menuPop.className='invoice-menu-pop';const printAction=document.createElement('button');printAction.type='button';printAction.innerHTML='<span class="menu-icon">▤</span><span>چاپ فاکتور</span>';printAction.addEventListener('click',()=>printInvoice(x.id,x));menuPop.append(printAction);if(x.status==='Posted'){const correctionAction=document.createElement('button');correctionAction.type='button';correctionAction.innerHTML='<span class="menu-icon">✎</span><span>اصلاح فاکتور</span>';correctionAction.addEventListener('click',()=>{window.location.href='/Accounting/InvoiceCorrections?invoiceId='+encodeURIComponent(x.id);});menuPop.append(correctionAction);}if(x.status==='Draft'){const removeDraft=document.createElement('button');removeDraft.type='button';removeDraft.innerHTML='<span class="menu-icon">⌫</span><span>حذف پیش‌نویس</span>';removeDraft.addEventListener('click',()=>deleteInvoice(x.id,x.number));menuPop.append(removeDraft);}else if(x.status==='Posted'||x.status==='Cancelled'){const historyAction=document.createElement('button');historyAction.type='button';historyAction.innerHTML='<span class="menu-icon">▤</span><span>'+(x.status==='Posted'?'حذف/ابطال امن و سوابق مالی':'مشاهده سوابق مالی و اسناد معکوس')+'</span>';historyAction.addEventListener('click',()=>showFinancialHistory(x.id,x.number));menuPop.append(historyAction);/* Final invoices are cancelled only from the financial-history window after linked transactions are resolved. */}menu.append(menuTrigger,menuPop);const positionMenu=()=>{menuPop.classList.remove('opens-left');const rect=menuTrigger.getBoundingClientRect();if(rect.left+210>window.innerWidth-8)menuPop.classList.add('opens-left');};menu.addEventListener('mouseenter',positionMenu);menu.addEventListener('focusin',positionMenu);td.append(menu);if(x.status==='Draft'){const edit=document.createElement('button');edit.className='secondary';edit.textContent='ویرایش';edit.addEventListener('click',()=>editInvoice(x.id));td.append(edit);const counterparty=accountSelect(x.kind==='Sales'?'Asset':'Liability',x.kind==='Sales'?'حساب دریافتنی':'حساب پرداختنی');const operating=accountSelect(x.kind==='Sales'?'Revenue':'Expense',x.kind==='Sales'?'حساب درآمد':'حساب هزینه');const tax=accountSelect(x.kind==='Sales'?'Liability':'Asset','حساب مالیات (در صورت نیاز)');if(x.kind==='Sales'){const defaultReceivable=accounts.find(a=>String(a.code).trim()==='1004'&&a.type==='Asset');const defaultRevenue=accounts.find(a=>String(a.code).trim()==='1003'&&a.type==='Revenue');if(defaultReceivable)counterparty.value=String(defaultReceivable.id);if(defaultRevenue)operating.value=String(defaultRevenue.id);}tax.required=Number(x.taxTotal)>0;if(Number(x.taxTotal)>0&&x.kind==='Sales'){const defaultTax=accounts.find(a=>String(a.code).trim()==='1005'&&a.type==='Liability');if(defaultTax)tax.value=String(defaultTax.id);}if(Number(x.taxTotal)===0){tax.append(new Option('بدون مالیات',''));tax.value='';}const b=document.createElement('button');b.textContent='ثبت نهایی و صدور سند';b.addEventListener('click',()=>postInvoice(x.id,x.kind,counterparty,operating,tax));td.append(counterparty,operating);if(Number(x.taxTotal)>0)td.append(tax);td.append(b);}tr.append(td);body.append(tr);}if(!filteredData.length){const tr=document.createElement('tr'),td=document.createElement('td');td.colSpan=10;td.textContent=data.length?'برای این نوع فاکتور موردی ثبت نشده است.':'هنوز فاکتوری ثبت نشده است.';tr.append(td);body.append(tr);}applyInvoiceListFilter();}

  let invoiceListPage=1;
  function normalizeInvoiceSearch(value){
    return String(value??'').toLocaleLowerCase()
      .replace(/[۰-۹]/g,d=>String('۰۱۲۳۴۵۶۷۸۹'.indexOf(d)))
      .replace(/[٠-٩]/g,d=>String('٠١٢٣٤٥٦٧٨٩'.indexOf(d)))
      .replace(/ي/g,'ی').replace(/ك/g,'ک')
      .replace(/[^\p{L}\p{N}]+/gu,'');
  }
  function applyInvoiceListFilter(){
    const body=$('invoiceRows'),search=$('invoiceSearch'),sizeSelect=$('invoicePageSize');
    if(!body||!search||!sizeSelect)return;
    const allRows=[...body.querySelectorAll('tr[data-invoice-list-item="true"]')];
    const query=normalizeInvoiceSearch(search.value);
    const matches=allRows.filter(row=>{
      const searchable=[...row.cells].slice(1,9).map(cell=>cell.textContent).join(' ');
      return !query||normalizeInvoiceSearch(searchable).includes(query);
    });
    const pageSize=Math.max(1,Number(sizeSelect.value)||20);
    const pageCount=Math.max(1,Math.ceil(matches.length/pageSize));
    invoiceListPage=Math.min(Math.max(1,invoiceListPage),pageCount);
    const start=(invoiceListPage-1)*pageSize,end=Math.min(start+pageSize,matches.length);
    const visible=new Set(matches.slice(start,end));
    for(const row of allRows)row.hidden=!visible.has(row);
    let noResults=body.querySelector('tr[data-invoice-search-empty="true"]');
    if(matches.length===0&&allRows.length>0){
      if(!noResults){noResults=document.createElement('tr');noResults.dataset.invoiceSearchEmpty='true';const cell=document.createElement('td');cell.colSpan=10;cell.textContent='با این عبارت جست‌وجو، فاکتوری پیدا نشد.';noResults.append(cell);body.append(noResults);}
      noResults.hidden=false;
    }else if(noResults){noResults.hidden=true;}
    const summary=$('invoiceListSummary');
    if(summary)summary.textContent=matches.length===0?(allRows.length===0?'فاکتوری برای این نوع ثبت نشده است.':'نتیجه‌ای یافت نشد'):('نمایش '+(start+1).toLocaleString('fa-IR')+' تا '+end.toLocaleString('fa-IR')+' از '+matches.length.toLocaleString('fa-IR')+' فاکتور');
    $('invoicePageIndicator').textContent='صفحه '+invoiceListPage.toLocaleString('fa-IR')+' از '+pageCount.toLocaleString('fa-IR');
    $('invoicePrevPage').disabled=invoiceListPage<=1;
    $('invoiceNextPage').disabled=invoiceListPage>=pageCount;
    $('invoicePagination').hidden=matches.length===0;
    updateBulkSelectAllState();
  }
  $('invoiceSearch').addEventListener('input',()=>{invoiceListPage=1;applyInvoiceListFilter();});
  $('invoicePageSize').addEventListener('change',()=>{invoiceListPage=1;applyInvoiceListFilter();});
  $('invoicePrevPage').addEventListener('click',()=>{if(invoiceListPage>1){invoiceListPage--;applyInvoiceListFilter();}});
  $('invoiceNextPage').addEventListener('click',()=>{invoiceListPage++;applyInvoiceListFilter();});

  function updateBulkSelectAllState(){
    const selectAll=$('selectAllInvoicePage'),body=$('invoiceRows');
    if(!selectAll||!body)return;
    const visible=[...body.querySelectorAll('tr[data-invoice-list-item="true"]')].filter(row=>!row.hidden);
    const checked=visible.filter(row=>row.querySelector('.bulk-invoice-checkbox')?.checked).length;
    selectAll.checked=visible.length>0&&checked===visible.length;
    selectAll.indeterminate=checked>0&&checked<visible.length;
    selectAll.disabled=visible.length===0;
  }
  function updateBulkInvoicePrintUi(){
    const button=$('toggleBulkInvoicePrint');
    if(!button)return;
    const count=selectedInvoicesForPrint.size;
    button.textContent=!bulkInvoicePrintMode?'انتخاب فاکتورها برای چاپ':count?'چاپ گروهی فاکتورها ('+count.toLocaleString('fa-IR')+')':'لغو انتخاب فاکتورها';
    button.className=bulkInvoicePrintMode&&count?'':'secondary';
    const table=$('invoiceTable');
    if(table)table.classList.toggle('bulk-print-mode',bulkInvoicePrintMode);
    updateBulkSelectAllState();
  }
  async function printSelectedInvoices(){
    const selected=[...selectedInvoicesForPrint.values()];
    if(!selected.length){$('message').textContent='ابتدا حداقل یک فاکتور را انتخاب کنید.';return;}
    const button=$('toggleBulkInvoicePrint');
    if(button)button.disabled=true;
    try{
      if(!window.GhoghnoosPrint||typeof window.GhoghnoosPrint.printDocuments!=='function')throw Error('مرکز چاپ گروهی بارگذاری نشده است؛ صفحه را بازخوانی کنید.');
      const options=[];
      for(const invoice of selected){
        const printOptions=await printInvoice(invoice.id,invoice,false,true);
        if(!printOptions)throw Error('آماده‌سازی فاکتور '+(invoice.number||'')+' برای چاپ ناموفق بود.');
        options.push(printOptions);
      }
      const opened=window.GhoghnoosPrint.printDocuments(options);
      if(!opened)throw Error('پنجره پیش‌نمایش چاپ باز نشد. اجازه بازشدن پنجره جدید را در مرورگر بررسی کنید.');
      $('message').textContent='پیش‌نمایش چاپ '+selected.length.toLocaleString('fa-IR')+' فاکتور آماده شد.';
      selectedInvoicesForPrint.clear();
      bulkInvoicePrintMode=false;
      for(const checkbox of $('invoiceRows').querySelectorAll('.bulk-invoice-checkbox'))checkbox.checked=false;
      updateBulkInvoicePrintUi();
    }catch(error){
      $('message').textContent=error.message||'آماده‌سازی چاپ گروهی ناموفق بود.';
    }finally{
      if(button)button.disabled=false;
    }
  }
  const bulkPrintButton=$('toggleBulkInvoicePrint');
  if(bulkPrintButton)bulkPrintButton.addEventListener('click',()=>{
    if(!bulkInvoicePrintMode){bulkInvoicePrintMode=true;updateBulkInvoicePrintUi();return;}
    if(!selectedInvoicesForPrint.size){bulkInvoicePrintMode=false;updateBulkInvoicePrintUi();return;}
    printSelectedInvoices();
  });
  const selectAllInvoicePage=$('selectAllInvoicePage');
  if(selectAllInvoicePage)selectAllInvoicePage.addEventListener('change',()=>{
    const checked=selectAllInvoicePage.checked;
    for(const row of $('invoiceRows').querySelectorAll('tr[data-invoice-list-item="true"]')){
      if(row.hidden)continue;
      const checkbox=row.querySelector('.bulk-invoice-checkbox');
      if(checkbox&&checkbox.checked!==checked){checkbox.checked=checked;checkbox.dispatchEvent(new Event('change',{bubbles:true}));}
    }
    updateBulkSelectAllState();
  });


 async function printInvoice(id, summary, officialMode = false, returnOptions = false) {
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

    const printOptions = {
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
    };
    if(returnOptions)return printOptions;
    window.GhoghnoosPrint.printDocument(printOptions);
  } catch (error) {
    $('message').textContent = error.message || 'آماده‌سازی چاپ فاکتور ناموفق بود.';
  }
}
async function refreshNumberPreview(){try{const r=await fetch('/api/accounting/settings/numbering'),d=await r.json();if(!r.ok)throw Error(d.message||'دریافت شماره بعدی ناموفق بود');$('number').value=$('kind').value==='Purchase'?d.purchaseInvoiceNextNumber:d.salesInvoiceNextNumber;}catch(e){$('message').textContent=e.message;}}
 function resetForm(){editingInvoiceId=null;$('kind').disabled=!!(requestedKind==='Sales'||requestedKind==='Purchase');$('number').value='';$('notes').value='';$('lines').replaceChildren();addLine();$('saveDraft').textContent='ذخیره پیش‌نویس';const cancel=$('cancelEdit');if(cancel)cancel.remove();refreshNumberPreview();}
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
 async function postInvoice(id,kind,counterparty,operating,tax){if(!counterparty.value||!operating.value||(tax.required&&!tax.value)){ $('message').textContent='حساب دریافتنی/پرداختنی، درآمد/هزینه و در صورت وجود مالیات را انتخاب کنید.';return;}if(!confirm('فاکتور ثبت نهایی شود و سند حسابداری مرتبط ایجاد شود؟'))return;try{const payload={counterpartyAccountId:Number(counterparty.value),operatingAccountId:Number(operating.value),taxAccountId:tax.value?Number(tax.value):null};const r=await fetch('/api/accounting/invoices/'+id+'/post',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload)}),d=await r.json();if(!r.ok)throw Error(d.message||'ثبت نهایی ناموفق بود');$('message').textContent=(d.message||'فاکتور و سند حسابداری ثبت شدند.')+(d.notificationStatus?' '+d.notificationStatus:'');await loadInvoices();const settle=confirm((kind==='Purchase'?'فاکتور خرید':'فاکتور فروش')+' با موفقیت ثبت نهایی شد. آیا مایل به '+(kind==='Purchase'?'پرداخت وجه این فاکتور':'دریافت وجه این فاکتور')+' هستید؟');if(settle){const paymentKind=kind==='Purchase'?'Payment':'Receipt';window.location.assign('/Accounting/Payments?kind='+paymentKind+'&invoiceId='+encodeURIComponent(id));}}catch(e){$('message').textContent=e.message;}}
 $('addLine').addEventListener('click',()=>addLine());$('kind').addEventListener('change',()=>{refreshNumberPreview();loadInvoices().catch(e=>$('message').textContent=e.message);});$('refresh').addEventListener('click',()=>loadInvoices().catch(e=>$('message').textContent=e.message));
 $('saveDraft').addEventListener('click',async()=>{try{const lines=[...$('lines').rows].map(tr=>({...Object.fromEntries([...tr.querySelectorAll('[data-field]')].map(i=>[i.dataset.field,i.dataset.moneyInput==='true'||i.type==='number'?Number(i.value):i.value.trim()])),stockItemId:tr.dataset.stockItemId?Number(tr.dataset.stockItemId):null}));if(!lines.length||lines.some(x=>!x.description||x.quantity<=0||x.unitPrice<0||x.discount<0))throw Error('حداقل یک ردیف معتبر وارد کنید؛ تعداد باید مثبت باشد.');const payload={kind:$('kind').value,number:editingInvoiceId?$('number').value.trim():'',invoiceDate:$('invoiceDate').value,partyId:Number($('party').value),notes:$('notes').value.trim(),lines};const url=editingInvoiceId?'/api/accounting/invoices/'+editingInvoiceId:'/api/accounting/invoices';const r=await fetch(url,{method:editingInvoiceId?'PUT':'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(payload)}),d=await r.json();if(!r.ok)throw Error(d.message||'ذخیره فاکتور ناموفق بود');$('message').textContent=d.message||(editingInvoiceId?'پیش‌نویس فاکتور ویرایش شد.':'پیش‌نویس فاکتور ذخیره شد.');resetForm();await loadInvoices();}catch(e){$('message').textContent=e.message;}});
 addLine();Promise.all([loadParties(),loadAccounts(),loadStockItems(),loadTaxRate(),refreshNumberPreview(),loadCompanyProfile()]).then(loadInvoices).catch(e=>$('message').textContent=e.message);
})();
