/* Finds which area a parent's own sentence is about, by simple words in Arabic and English. It only chooses which
   questions and which kind of specialist to show, and the parent can change it. Nothing leaves the page. */
(() => {
  'use strict';
  const plain = s => String(s || '').toLowerCase().normalize('NFKD').replace(/[\u064b-\u065f\u0670\u0300-\u036f\u0640]/g, '').replace(/[أإآٱ]/g, 'ا').replace(/ى/g, 'ي').replace(/ة/g, 'ه').replace(/[’‘]/g, "'").replace(/[^\p{L}\p{N}']+/gu, ' ').trim();
  // Arabic: a word may start with و ف ال or a verb prefix. English: the start of a word.
  const arabic = stems => new RegExp('(?:^| )(?:و|ف)?(?:ال|بال|عال|لل|ل)?(?:بي|بت|بن|ب|ي|ت|ن)?(?:' + stems + ')', 'g'), english = stems => new RegExp('\\b(?:' + stems + ')', 'g');
  const areas = {
    sleep: [arabic('نوم|نام|صحي بالليل|صحي كثير|كوابيس|سهر'), english('sleep|slept|bedtime|nap|nightmare|awake|wakes?|waking')],
    feeding: [arabic('اكل|اكله|طعام|رضاع|رضع|حليب|بلع|مضغ|وجب|شهي|استفرغ'), english('eat|food|feed|meal|chew|swallow|milk|picky|appetite')],
    speech: [arabic('حكي|كلام|كلم|كلمات|كلمه|نطق|لغه|تاتا|تهته|لفظ|رد علي اسم|رد لما'), english('talk|speak|speech|words?\\b|say|language|stutter|stammer|pronounc|responds? to')],
    behaviour: [arabic('عصب|عصبي|عنيد|عناد|ضرب|صرخ|صراخ|عض\\b|عض |يعض|تركيز|ركز|حركه زايده|فرط|سمع الكلام|سمع كلام|رد علي|نوبات|سلوك'), english('tantrum|angry|anger|hits?\\b|hitting|bites?\\b|biting|scream|focus|attention|hyper|listen|behav|aggress')],
    emotional: [arabic('خاف|خوف|خايف|قلقان|زعل|حزين|حزن|بكي|عيط|تعلق في|انفصال|خجول'), english('afraid|fear|scared|anxious|sad\\b|cry|cries|shy|separation|clingy')],
    learning: [arabic('تعلم|دراسه|الوان|ارقام|عد لل|حروف|قراء|كتابه|استيعاب|فهم الدرس'), english('learn|colou?rs?|count|letters|numbers|reading|school work|puzzle')],
    sensory: [arabic('اصوات عاليه|صوت عالي|ضجه|لمس|ملمس|اواعي|ملابس|ضو|حساس من'), english('loud|noise|texture|touch|clothes|tags|bright light|sensory')],
    medical: [arabic('شاف|شوف|نظر|عيون|سمع|سمعه|حراره|وجع|مرض|دوا|تشنج|وزن'), english('hear|vision|sees?\\b|eyes?\\b(?! contact)|fever|pain|sick|seizure|weight|medicine')],
    genetic: [arabic('داون|متلازمه|وراثي|جيني'), english('down syndrome|syndrome|genetic|chromosom')],
    everyday: [arabic('حضانه|روضه|اصحاب|صحاب|لعب مع|حمام|حفاض|بيبي|لبس لحال'), english('nursery|preschool|kindergarten|friends?|toilet|potty|diaper|nappy|other (?:kids|children)|dress')],
    development: [arabic('مشي|زحف|قعد|وقف علي|وقع كثير|تاخر|متاخر|نمو|تطور|توحد|بطل يعمل|بطلت تعمل'), english('walk|crawl|sit|stand|falls?\\b|delay|late\\b|develop|autis|milestone|clumsy')]
  };
  function guess(text) {
    const words = plain(text); let best = null, top = 0;
    for (const [id, tests] of Object.entries(areas)) { const n = tests.reduce((sum, re) => sum + (words.match(re) || []).length, 0) + (id === 'behaviour' && /سمع (ال)?كلام/.test(words) ? 2 : 0) + (id === 'emotional' && /خاف|خوف|scared|afraid/.test(words) ? 1 : 0); if (n > top) { top = n; best = id; } }
    return best;
  }
  const urgent = text => /(?:ما|مش|لا|بطل|بطلت) ?(?:عم )?(?:قادر |قادره )?(?:ب|بي|بت|ي|ت)?تنفس|ختنق|ختناق|تشنج|فقد الوعي|غاب عن الوعي|(?:صار|صارت|يصير|بصير|تصير|وجهه|وجهها|شفايفه|شفايفها|لونه|لونها) (?:لونه |لونها )?(?:ازرق|زرق)|[يت]اذي حال|not breathing|can ?'?t breathe|(?:struggl\w+|trouble|difficulty|hard)(?: to| with| for (?:him|her) to)? breath|chok|seizure|unconscious|turn(?:s|ed|ing) blue|hurt(?:s|ing)? (?:himself|herself|themself)/.test(plain(text));
  window.RafiqConcernWords = { guess, urgent, plain };
})();
