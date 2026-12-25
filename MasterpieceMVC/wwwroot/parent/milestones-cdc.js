/* Phase 4: short examples from the CDC "Learn the Signs. Act Early." milestone
   checklists (2022 revision), paraphrased for parents. Each checkpoint links to the
   original CDC page through RafiqAgeContent.milestoneResource(). CDC lists what most
   children (75% or more) can do by each age. These are examples to notice, not a
   test, a score, or a diagnosis, and Rafiq never compares a child against them. */
(() => {
 'use strict';
 const source={publisher:'Centers for Disease Control and Prevention (CDC)',programme:'Learn the Signs. Act Early.',revision:'2022 checklists',url:'https://www.cdc.gov/act-early/milestones/',checkedAt:'2026-11-13',note:'Paraphrased examples; the CDC page has the full list.'};
 const domains={
  social:{en:'Social and emotional',ar:'اجتماعي وعاطفي',icon:'smile'},
  language:{en:'Language and communication',ar:'اللغة والتواصل',icon:'talk'},
  cognitive:{en:'Learning and thinking',ar:'التعلّم والتفكير',icon:'puzzle'},
  movement:{en:'Movement and physical',ar:'الحركة والجسم',icon:'move'}
 };
 // The examples themselves are kept in the database (Views/Parent/Milestones.cshtml writes them here); an administrator can change their words.
 const checkpoints=window.RafiqMilestoneLists||{};
 // Uses the same checkpoint the CDC link uses, so text and link always match.
 function forContext(context){const resource=window.RafiqAgeContent?.milestoneResource(context);if(!resource)return null;const month=resource.minMonths;return checkpoints[month]?{month,resource,items:checkpoints[month]}:null;}
 window.RafiqMilestoneGuide={source,domains,checkpoints,forContext};
})();
