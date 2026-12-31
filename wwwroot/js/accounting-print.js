(() => {
  'use strict';

  const escapeHtml = value => String(value ?? '').replace(/[&<>"']/g, ch => ({
    '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
  })[ch]);

  const text = value => value === null || value === undefined || value === '' ? '—' : String(value);

  function buildDocumentHtml(options) {
    if (!options || typeof options !== 'object') throw new Error('اطلاعات سند برای چاپ معتبر نیست.');

    const title = text(options.title || 'سند حسابداری');
    const theme = options.officialInvoice === true ? ' official-invoice-form' : (options.theme === 'invoice-premium' ? ' invoice-premium' : '');
    const subtitle = text(options.subtitle || 'سامانه حسابداری و مدیریت مالی ققنوس');
    const number = text(options.number);
    const metadata = Array.isArray(options.metadata) ? options.metadata : [];
    const headers = Array.isArray(options.table?.headers) ? options.table.headers : [];
    const rows = Array.isArray(options.table?.rows) ? options.table.rows : [];
    const totals = Array.isArray(options.totals) ? options.totals : [];
    const notes = text(options.notes);
    const signatures = Array.isArray(options.signatures) && options.signatures.length
      ? options.signatures : ['تهیه‌کننده / صادرکننده', 'بررسی و تأیید'];

    const officialInvoice = options.officialInvoice === true;
    const invoiceDate = text(options.invoiceDate);
    const customerInfo = options.customerInfo && typeof options.customerInfo === 'object' ? options.customerInfo : {};
    const sellerInfo = options.sellerInfo && typeof options.sellerInfo === 'object' ? options.sellerInfo : {};
    const logoDataUrl = typeof sellerInfo.logoDataUrl === 'string' &&
      /^data:image\/(png|jpeg|webp);base64,/i.test(sellerInfo.logoDataUrl) ? sellerInfo.logoDataUrl : '';
    const sellerLogoHtml = officialInvoice && logoDataUrl
      ? '<img class="brand-logo" src="' + escapeHtml(logoDataUrl) + '" alt="لوگوی فروشنده">'
      : '';
    const infoBox = (heading, info) => {
      const fields = [
        ['نام', info.name],
        ['کد اقتصادی', info.economicCode],
        ['کد ملی', info.nationalId],
        ['آدرس', info.address]
      ].filter(([, value]) => value !== null && value !== undefined && String(value).trim() !== '');
      return '<section class="party-info-box"><h3>' + escapeHtml(heading) + '</h3>' +
        fields.map(([label, value]) => '<div class="party-info-row"><span>' + escapeHtml(label) +
          '</span><strong>' + escapeHtml(value) + '</strong></div>').join('') + '</section>';
    };
    const officialPartiesHtml = officialInvoice
      ? '<section class="official-parties">' + infoBox('اطلاعات مشتری', customerInfo) +
        infoBox('اطلاعات فروشنده', sellerInfo) + '</section>'
      : '';
    const metadataHtml = officialInvoice ? '' : metadata.map(item =>
      '<div class="meta-item"><span class="label">' + escapeHtml(item.label) +
      '</span><strong>' + escapeHtml(text(item.value)) + '</strong></div>'
    ).join('');

    const tableHtml = headers.length
      ? '<table class="items"><thead><tr>' + headers.map(h => '<th>' + escapeHtml(h) + '</th>').join('') +
        '</tr></thead><tbody>' + (rows.length
          ? rows.map(row => '<tr>' + headers.map((_, i) => '<td>' + escapeHtml(Array.isArray(row) ? text(row[i]) : '') + '</td>').join('') + '</tr>').join('')
          : '<tr><td colspan="' + headers.length + '" class="empty">ردیفی برای نمایش ثبت نشده است.</td></tr>') +
        '</tbody></table>'
      : '';

    const printableTotals = officialInvoice
      ? totals.filter(item => item.label !== 'مانده حساب (ریال)')
      : totals.filter(item => !/مالیات\s*و\s*عوارض/.test(String(item.label || '')));
    const totalsHtml = printableTotals.length
      ? '<section class="totals">' + printableTotals.map(item =>
        '<div class="total-row' + (item.emphasis ? ' emphasis' : '') + (item.amountInWords ? ' amount-in-words' : '') + (item.followedByWords ? ' followed-by-words' : '') + '"><span>' + escapeHtml(item.label) +
        '</span><strong>' + escapeHtml(text(item.value)) + '</strong></div>'
      ).join('') + '</section>'
      : '';

    const notesHtml = notes !== '—' ? '<section class="notes"><strong>توضیحات / شرح</strong><p>' + escapeHtml(notes) + '</p></section>' : '';
    const signaturesHtml = '<section class="signatures">' + signatures.map(label =>
      '<div>' + escapeHtml(label) + '</div>'
    ).join('') + '</section>';

    const html = '<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8">' +
      '<meta name="viewport" content="width=device-width,initial-scale=1"><title>' + escapeHtml(title + ' ' + number) +
      '</title><style>' +
      '*{box-sizing:border-box}html{background:#fff}body{margin:0;background:#fff;color:#000;font:12px/1.9 Tahoma,Arial,sans-serif}' +
      '.sheet{max-width:1000px;margin:20px auto;padding:28px;background:#fff;border:1px solid #777}' +
      '.top{display:flex;justify-content:space-between;align-items:flex-start;gap:20px;padding-bottom:15px;border-bottom:2px solid #000}' +
      '.brand-title-row{display:flex;align-items:center;gap:9px}.brand h1{font-size:20px;margin:0;color:#000}.brand p{font-size:10px;margin:4px 0 0;color:#333}.brand-logo{display:block;max-width:52px;max-height:36px;object-fit:contain;flex:0 0 auto;margin:0}' +
      '.document-title{text-align:left}.document-title h2{font-size:21px;margin:0 0 4px;color:#000}.document-title span{font-size:10px;color:#333}' +
      '.meta{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:9px;margin:18px 0}' +
      '.meta-item{min-width:0;padding:10px 12px;border:1px solid #888;background:#fff}.label{display:block;font-size:10px;color:#444;margin-bottom:4px}.meta-item strong{font-size:12px;overflow-wrap:anywhere;color:#000}' +
      '.items{width:100%;border-collapse:collapse;margin-top:16px}.items th,.items td{padding:8px;border:1px solid #777;text-align:right;vertical-align:top;overflow-wrap:anywhere}' +
      '.items th{font-weight:bold;background:#fff;color:#000;border-bottom:2px solid #000}.items tr{break-inside:avoid}.items .empty{text-align:center;color:#333}' +
      '.num{white-space:nowrap;font-variant-numeric:tabular-nums}.totals{width:min(100%,440px);margin:16px 0 0 auto;border:1px solid #777}' +
      '.total-row{display:flex;justify-content:space-between;gap:18px;padding:8px 11px;border-bottom:1px solid #bbb}.total-row:last-child{border-bottom:0}.total-row.emphasis{font-size:14px;font-weight:bold;border-top:2px solid #000}' +
      '.notes{margin-top:16px;padding:10px 12px;border:1px dashed #777}.notes strong{font-size:11px}.notes p{margin:5px 0 0;white-space:pre-wrap;overflow-wrap:anywhere}' +
      '.signatures{display:flex;justify-content:space-between;gap:35px;margin-top:38px;text-align:center}.signatures div{width:42%;min-height:45px;padding-top:9px;border-top:1px dashed #555;color:#222;font-size:11px}' +
      '.footer{display:flex;justify-content:space-between;gap:15px;margin-top:24px;padding-top:9px;border-top:1px solid #888;font-size:9px;color:#333}' +
      '.sheet.invoice-premium{max-width:900px;padding:20px 22px;border:1px solid #222;border-radius:10px;position:relative}' +
      '.invoice-premium .top{align-items:center;padding:0 0 20px;border-bottom:3px double #111;position:relative}' +
      '.invoice-premium .brand h1{font-size:23px;letter-spacing:.3px;font-weight:800}' +
      '.invoice-premium .brand p{font-size:10px;letter-spacing:.2px;margin-top:6px}' +
      '.invoice-premium .document-title{text-align:left;min-width:185px;padding:13px 16px;border:1px solid #222;border-radius:10px;position:relative}' +
      '.invoice-premium .document-title:before{content:"";position:absolute;top:-1px;right:-1px;left:-1px;height:4px;background:#111}' +
      '.invoice-premium .document-title h2{font-size:22px;line-height:1.5;margin:0 0 5px}' +
      '.invoice-premium .document-title span{display:block;font-size:12px;font-weight:700;padding-top:4px;border-top:1px solid #aaa}' +
      '.invoice-premium .meta{grid-template-columns:repeat(2,minmax(0,1fr));gap:0;margin:14px 0 16px;border:1px solid #777;border-radius:11px;overflow:hidden}' +
      '.invoice-premium .meta-item{display:flex;align-items:center;gap:12px;padding:9px 12px;border:0;border-bottom:1px solid #ccc;background:#fff}' +
      '.invoice-premium .meta-item:nth-child(odd){border-left:1px solid #ccc}' +
      '.invoice-premium .meta-item:nth-last-child(-n+2){border-bottom:0}' +
      '.invoice-premium .meta-item .label{min-width:75px;margin:0;font-size:10px}' +
      '.invoice-premium .meta-item strong{font-size:12px;font-weight:700}' +
      '.official-parties{display:grid;grid-template-columns:1fr;gap:12px;margin:20px 0 22px}' +
      '.party-info-box{border:1px solid #555;border-radius:8px;overflow:hidden;break-inside:avoid}' +
      '.party-info-box h3{font-size:12px;margin:0;padding:7px 12px;background:#eee;border-bottom:1px solid #777}' +
      '.party-info-row{display:flex;gap:12px;padding:6px 12px;border-bottom:1px solid #ddd;align-items:flex-start}' +
      '.party-info-row:last-child{border-bottom:0}' +
      '.party-info-row span{min-width:95px;font-weight:700;flex-shrink:0}' +
      '.party-info-row strong{font-weight:400;overflow-wrap:anywhere}' +
      '.invoice-premium .document-title span{line-height:1.9}' +
      '@media screen and (min-width:700px){.official-parties{grid-template-columns:1fr}}' +
      '.invoice-premium .items{margin-top:14px;border:1px solid #888;border-radius:10px;border-collapse:separate;border-spacing:0;overflow:hidden}' +
      '.invoice-premium .items th{font-size:9px;padding:6px 5px;border-top:1px solid #111;border-bottom:2px solid #111;background:#f2f2f2}' +
      '.invoice-premium .items td{padding:5px 5px;border-color:#aaa}' +
      '.invoice-premium .items tbody tr:nth-child(even) td{background:#f8f8f8}' +
      '.invoice-premium .items td:last-child{font-weight:700}' +
      '.invoice-premium .totals{width:min(100%,390px);margin-top:6px;border:1px solid #333;border-radius:7px;overflow:hidden}' +
      '.invoice-premium .total-row{padding:3px 8px;border-bottom:1px solid #ddd;line-height:1.45;font-size:10px}' +
      '.invoice-premium .total-row.followed-by-words{border-bottom:0!important}' +
      '.invoice-premium .total-row.amount-in-words{padding:2px 8px;border-top:0!important;border-bottom:1px solid #333!important;font-size:10px}' +
      '.invoice-premium .total-row.amount-in-words span{font-weight:700;white-space:nowrap}' +
      '.invoice-premium .total-row.amount-in-words strong{font-weight:500;text-align:right}' +
      '.invoice-premium .total-row.emphasis{margin-top:0;padding:4px 8px;font-size:12px;background:#ededed;border-top:2px solid #111}' +
      '.invoice-premium .notes{margin-top:6px;padding:5px 8px;border:1px solid #aaa;border-radius:7px;font-size:9px;line-height:1.35}.invoice-premium .notes strong{font-size:9px}.invoice-premium .notes p{margin:2px 0 0;line-height:1.35}' +
      '.invoice-premium .signatures{margin-top:12px;gap:20px}' +
      '.invoice-premium .signatures div{min-height:25px;border-top:1px solid #444;border-radius:5px 5px 0 0;padding-top:4px;font-size:8px;line-height:1.35}' +
      '.invoice-premium .footer{margin-top:7px;padding-top:4px;border-top:1px solid #222;font-size:7px;line-height:1.3}' +
      '.official-invoice-form{max-width:1000px;padding:8px;border:1px solid #333;border-radius:0;font-size:10px;line-height:1.5}' +
      '.official-invoice-form .top{align-items:center;gap:8px;padding:1px 0 4px;border-bottom:1px solid #222}' +
      '.official-invoice-form .brand h1{font-size:17px;font-weight:700;letter-spacing:0}' +
      '.official-invoice-form .brand p{font-size:7px;margin-top:1px;line-height:1.2}' +
      '.official-invoice-form .brand-title-row{gap:5px}.official-invoice-form .brand h1{font-size:15px}.official-invoice-form .brand-logo{max-width:32px;max-height:25px;margin:0}' +
      '.official-invoice-form .document-title{min-width:130px;padding:1px 4px;border:0;border-radius:0;text-align:center}' +
      '.official-invoice-form .document-title:before{display:none}' +
      '.official-invoice-form .document-title h2{font-size:15px;margin:0;line-height:1.35}' +
      '.official-invoice-form .document-title span{font-size:10px;line-height:1.7;border:0}' +
      '.official-invoice-form .official-parties{display:grid;grid-template-columns:1fr 1fr;gap:4px;margin:4px 0}' +
      '.official-invoice-form .party-info-box{border:1px solid #555;border-radius:0}' +
      '.official-invoice-form .party-info-box h3{font-size:10px;text-align:center;padding:2px 4px;background:#173b63;color:#fff;border-bottom:1px solid #333;line-height:1.35}' +
      '.official-invoice-form .party-info-row{gap:4px;padding:2px 4px;font-size:9px;line-height:1.35}' +
      '.official-invoice-form .party-info-row span{min-width:55px}' +
      '.official-invoice-form .items{margin-top:4px;border-collapse:collapse;border-radius:0}' +
      '.official-invoice-form .items th{font-size:9px;padding:3px;background:#173b63;color:#fff;border:1px solid #333;line-height:1.35}' +
      '.official-invoice-form .items td{font-size:9px;padding:3px;border:1px solid #555;line-height:1.35}' +
      '.official-invoice-form .totals{width:100%;margin-top:3px;border:1px solid #555;border-radius:0}' +
      '.official-invoice-form .total-row{padding:2px 5px;font-size:10px;line-height:1.45}' +
      '.official-invoice-form .total-row.emphasis{font-size:13px;background:#e9eef4}' +
      '.official-invoice-form .notes{margin-top:3px;padding:3px;border-radius:0}' +
      '.official-invoice-form .signatures{margin-top:7px;gap:8px}' +
      '.official-invoice-form .signatures div{font-size:8px;min-height:20px;border-top:1px solid #555;border-radius:0;padding-top:3px}' +
      '.official-invoice-form .footer{margin-top:4px;padding-top:2px;border-top:1px solid #555;font-size:7px}' +
      '.no-print{text-align:center;margin-top:20px}.no-print button{border:1px solid #000;background:#fff;color:#000;padding:9px 18px;font:inherit;cursor:pointer}' +
      '@page{margin:12mm}@media print{html,body{width:100%!important;max-width:100%!important;margin:0!important;padding:0!important;background:#fff!important;color:#000!important}.sheet{max-width:none;margin:0;padding:0;border:0}.sheet.invoice-premium{width:100%!important;max-width:100%!important;margin:0 auto!important;padding:0!important;border:0!important;border-radius:0!important;overflow:visible!important}.no-print{display:none!important}*{background:#fff!important;background-image:none!important;color:#000!important;box-shadow:none!important;text-shadow:none!important;border-color:#666!important;-webkit-print-color-adjust:economy!important;print-color-adjust:economy!important}.top{border-bottom:2px solid #000!important}.items th{border-bottom:2px solid #000!important}thead{display:table-header-group}tr{break-inside:avoid}.meta-item,.notes,.totals{break-inside:avoid}}' +
      '</style></head><body><main class="sheet' + theme + '"><header class="top"><div class="brand">' + '<div class="brand-title-row">' + sellerLogoHtml + '<h1>' +
      escapeHtml(officialInvoice && sellerInfo.name ? sellerInfo.name : 'ققنوس') + '</h1></div><p>' +
      escapeHtml(subtitle) + '</p></div><div class="document-title"><h2>' + escapeHtml(title) +
      '</h2><span>' + (officialInvoice ? 'شماره فاکتور: ' + escapeHtml(number) + '　 |　 تاریخ: ' + escapeHtml(invoiceDate) : 'شماره سند: ' + escapeHtml(number)) + '</span></div></header>' +
      officialPartiesHtml +
      (metadataHtml ? '<section class="meta">' + metadataHtml + '</section>' : '') +
      tableHtml + totalsHtml + notesHtml + signaturesHtml +
      '<footer class="footer"><span>تهیه‌شده توسط سامانه حسابداری ققنوس</span><span>شماره: ' + escapeHtml(number) +
      '</span></footer><div class="no-print"><button type="button" onclick="window.print()">چاپ / ذخیره PDF</button></div></main><script>(function(){var pageRule=document.getElementById("pageSettings");function applyPaper(){var size=document.getElementById("paperSize").value;var orientation=document.getElementById("paperOrientation").value;pageRule.textContent="@page{size:"+size+" "+orientation+";margin:8mm}";document.documentElement.dataset.paper=size+"-"+orientation;}document.getElementById("paperSize").addEventListener("change",applyPaper);document.getElementById("paperOrientation").addEventListener("change",applyPaper);document.getElementById("printNow").addEventListener("click",function(){applyPaper();window.print();});applyPaper();})();</script></body></html>';


    return html;
  }

  function openPrintWindow(html) {
    const win = window.open('', '_blank', 'width=1000,height=850');
    if (!win) {
      alert('برای چاپ سند، اجازه بازشدن پنجره جدید (Pop-up) را در مرورگر فعال کنید.');
      return false;
    }
    win.document.open();
    win.document.write(html);
    win.document.close();
    win.focus();
    win.setTimeout(() => { if (!win.closed) win.print(); }, 350);
    return true;
  }

  function printDocument(options) {
    return openPrintWindow(buildDocumentHtml(options));
  }

  function printDocuments(optionsList) {
    if (!Array.isArray(optionsList) || optionsList.length === 0) {
      throw new Error('حداقل یک فاکتور برای چاپ انتخاب کنید.');
    }
    const documents = optionsList.map(options => buildDocumentHtml(options));
    const firstStyle = documents[0].match(/<style>([\s\S]*?)<\/style>/i);
    if (!firstStyle) throw new Error('قالب مرکزی چاپ در دسترس نیست.');
    const sheets = documents.map(html => {
      const match = html.match(/<main class="sheet[^"]*">[\s\S]*?<\/main>/i);
      if (!match) throw new Error('قالب یکی از فاکتورها برای چاپ آماده نشد.');
      return match[0]
        .replace(/<div class="no-print">[\s\S]*?<\/div>/i, '')
        .replace('<main class="sheet', '<main class="sheet batch-sheet');
    });
    const batchCss = firstStyle[1] +
      '@media screen{.batch-sheet{margin-bottom:30px}.batch-sheet:not(:last-of-type){position:relative}.batch-sheet:not(:last-of-type)::after{content:"فاکتور بعدی";display:block;text-align:center;margin-top:18px;color:#666}}' +
      '@media print{.batch-sheet{break-after:page;page-break-after:always}.batch-sheet:last-of-type{break-after:auto;page-break-after:auto}}';
    const html = '<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8">' +
      '<meta name="viewport" content="width=device-width,initial-scale=1"><title>پیش‌نمایش چاپ گروهی فاکتورها</title><style>' +
      batchCss + '</style></head><body>' + sheets.join('') +
      '<div class="no-print"><button type="button" onclick="window.print()">چاپ همه فاکتورها / ذخیره PDF</button></div>' +
      '</body></html>';
    return openPrintWindow(html);
  }

  window.GhoghnoosPrint = Object.freeze({ printDocument, printDocuments });
})();
