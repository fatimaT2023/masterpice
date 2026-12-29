/* =========================================
   RAFIQ SHARED NOTIFICATIONS
========================================= */


/* =========================================
   STORAGE HELPERS
========================================= */

function getRafiqNotifications() {
 try{const all=JSON.parse(RafiqData.getItem('rafiqNotifications')||'[]'),id=window.RafiqFamily?.owner()||RafiqData.identity('rafiqParentUserId')||'legacy-browser';const prefs=JSON.parse(RafiqData.getItem('rafiqNotificationPreferences_'+id)||'{}');return all.filter(n=>{
 const accessible=n.childId?window.RafiqFamily?.canAccessId(n.childId):n.familyId?window.RafiqFamily?.member(n.familyId):n.ownerId?n.ownerId===id:id==='legacy-browser';
 const category=n.type==='message'?'messages':n.type==='subscription'?'familyPlan':['booking','cancelled'].includes(n.type)?'appointments':'childUpdates';return accessible&&prefs[category]!==false;
 }).map(n=>({...n,read:!!n.readBy?.[id]}));}catch{return [];}
}
function saveRafiqNotifications(notifications){
 const id=window.RafiqFamily?.owner()||RafiqData.identity('rafiqParentUserId')||'legacy-browser',all=JSON.parse(RafiqData.getItem('rafiqNotifications')||'[]');
 for(const notification of notifications){const index=all.findIndex(n=>n.id===notification.id);const previous=index<0?{}:all[index];const record={...previous,...notification,read:false,readBy:{...previous.readBy,[id]:!!notification.read}};if(index<0)all.unshift(record);else all[index]=record;}
 RafiqData.setItem('rafiqNotifications',JSON.stringify(all));window.dispatchEvent(new Event('rafiqNotificationsChanged'));
}

/* =========================================
   CREATE NOTIFICATION

   Other pages can call:

   createRafiqNotification({
      type: "booking",
      title: "...",
      message: "...",
      link: "Bookings"
   });
========================================= */

function createRafiqNotification({
  type = "default",
  title = "RAFIQ",
  message = "",
  link = null,
  childId = null,
  familyId = null
}) {

  const notifications =
    getRafiqNotifications();


  const notification = {

    id:
      "notification_" +
      Date.now() +
      "_" +
      Math.random()
        .toString(16)
        .slice(2),

    type,

    title,

    message,

    link,

    childId,
    familyId,
    ownerId: !childId&&!familyId?(window.RafiqFamily?.owner()||RafiqData.identity('rafiqParentUserId')||"legacy-browser"):null,
    createdBy: window.RafiqFamily?.owner()||null,

    read:
      false,

    createdAt:
      new Date().toISOString()
  };


  notifications.unshift(
    notification
  );


  /*
    Keep latest 50 notifications.
  */

  const limited =
    notifications.slice(
      0,
      50
    );


  saveRafiqNotifications(
    limited
  );


  return notification;
}


/* Make helper available to other JS files */

window.createRafiqNotification =
  createRafiqNotification;


/* =========================================
   WORDING
   The server writes notices in English; these are the same sentences in Arabic.
========================================= */

const NOTICE_AR = {
  "Appointment confirmed": "تأكّد الموعد",
  "Appointment request declined": "ما انقبل طلب الموعد",
  "Appointment cancelled": "انلغى الموعد",
  "New time proposed": "في اقتراح لوقت ثاني",
  "Session completed": "خلصت الجلسة",
  "The specialist’s report will appear on the appointment when it is sent.": "تقرير المختص بيظهر مع الموعد أول ما ينبعت.",
  "New message from your specialist": "رسالة جديدة من المختص",
  "Follow-up accepted": "انقبلت المتابعة",
  "Follow-up request declined": "ما انقبل طلب المتابعة",
  "Your specialist reviewed a shared entry": "المختص شاف ملاحظة شاركتوها",
  "Open the family conversation to read the recommendation.": "افتحوا المحادثة لتقرؤوا التوصية.",
  "Your specialist’s report is ready": "تقرير المختص جاهز",
  "Read the summary and recommendations, then mark what you tried at home.": "اقرؤوا الملخص والتوصيات، وعلّموا على اللي جرّبتوه بالبيت.",
  "New reply to your comment": "في رد على تعليقكم",
  "Another family replied to your comment.": "أهل ثانيين ردّوا على تعليقكم.",
  "Reply from RAFIQ support": "رد من فريق رفيق",
  "Support request resolved": "انحل طلب الدعم",
  "Family Plus activated": "تفعّل اشتراك Family Plus",
  "Your family subscription is active for all linked caregivers.": "الاشتراك شغّال لكل مقدّمي الرعاية بالعائلة.",
  "Activity response saved": "انحفظت نتيجة النشاط",
  "Child concern saved": "انحفظ القلق بسجل الطفل",
  "Child record updated": "تحدّث سجل الطفل"
};

const NOTICE_AR_PATTERNS = [
  [/^(.+) confirmed the session on (.+)\.$/, "تأكّدت جلستكم مع $1 يوم $2."],
  [/^(.+) could not take this request\. You can choose another time or specialist\.$/, "ما زبط هالطلب مع $1. بتقدروا تختاروا وقت أو مختص ثاني."],
  [/^The RAFIQ team cancelled the session with (.+?) on (\S+)\. Reason: (.+)$/, "فريق رفيق ألغى جلستكم مع $1 يوم $2. السبب: $3"],
  [/^(.+) proposed (.+) at (\S+) (AM|PM)\. Accept it or cancel\.$/, (all, who, day, time, half) => "وصلكم اقتراح من " + who + ": يوم " + day + " الساعة " + time + (half === "AM" ? " صباحاً" : " مساءً") + ". وافقوا عليه أو الغوه."],
  [/^(.+) replied to your comment\.$/, "$1 ردّ على تعليقكم."],
  [/^(.+) sent a message\.$/, "وصلتكم رسالة من $1."],
  [/^(.+) accepted ongoing follow-up\. You can message now\.$/, "انقبلت المتابعة مع $1. بتقدروا تراسلوا هلّق."],
  [/^(.+) is not able to take this follow-up\.$/, "المتابعة مع $1 مش متاحة حالياً."],
  [/^(.+) updated a shared child record\.$/, "في تحديث على سجل الطفل المشترك من $1."],
  [/^The support team replied to your request: (.+)$/s, "فريق الدعم رد على طلبكم: $1"],
  [/^Your request was marked as resolved: (.+)$/s, "طلبكم صار محلول: $1"]
];

function noticeText(english, arabic) {
  const ar = document.documentElement.lang === "ar";
  const day = iso => new Date(iso + "T12:00:00").toLocaleDateString(ar ? "ar-JO-u-nu-latn" : "en-GB", { day: "numeric", month: "long" });
  const text = String(english ?? "").replace(/\b\d{4}-\d{2}-\d{2}\b/g, iso => Number.isNaN(Date.parse(iso)) ? iso : day(iso));
  if (!ar) return text;
  if (arabic) return arabic;
  const plain = text.replace(/'/g, "’");
  if (NOTICE_AR[plain]) return NOTICE_AR[plain];
  for (const [pattern, words] of NOTICE_AR_PATTERNS) if (pattern.test(text)) return text.replace(pattern, words);
  return text;
}


/* =========================================
   TIME LABEL
========================================= */

function getNotificationTimeLabel(dateString) {
  const ar = document.documentElement.lang === "ar", date = new Date(dateString);
  if (Number.isNaN(date.getTime())) return "";
  const minutes = Math.floor((Date.now() - date.getTime()) / 60000), hours = Math.floor(minutes / 60), days = Math.floor(hours / 24);
  const ago = (n, unit, [one, two, few, many]) => ar
    ? "قبل " + (n === 1 ? one : n === 2 ? two : n + " " + (n <= 10 ? few : many))
    : n + " " + unit + (n === 1 ? "" : "s") + " ago";
  if (minutes < 1) return ar ? "هلّق" : "Just now";
  if (minutes < 60) return ago(minutes, "minute", ["دقيقة", "دقيقتين", "دقايق", "دقيقة"]);
  if (hours < 24) return ago(hours, "hour", ["ساعة", "ساعتين", "ساعات", "ساعة"]);
  if (days < 7) return ago(days, "day", ["يوم", "يومين", "أيام", "يوم"]);
  return date.toLocaleDateString(ar ? "ar-JO-u-nu-latn" : "en-GB", { month: "short", day: "numeric" });
}


/* =========================================
   ICON
========================================= */

const noticeIcon = paths => '<svg class="notification-line-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">' + paths + "</svg>";
const NOTICE_ICONS = {
  booking: '<rect x="4" y="5" width="16" height="15" rx="3"/><path d="M4 10h16M8 3v4M16 3v4m-7 8 2 2 4-4"/>',
  cancelled: '<rect x="4" y="5" width="16" height="15" rx="3"/><path d="M4 10h16M8 3v4M16 3v4m-6 7 4 4m0-4-4 4"/>',
  reminder: '<circle cx="12" cy="13" r="8"/><path d="M12 9v4l3 2M5 3 2 6M19 3l3 3"/>',
  message: '<path d="M20 11.5a7.5 7.5 0 0 1-11 6.6L4 20l1.9-5A7.5 7.5 0 1 1 20 11.5Z"/>',
  followup: '<path d="M20 11.5a7.5 7.5 0 0 1-11 6.6L4 20l1.9-5A7.5 7.5 0 1 1 20 11.5Z"/><path d="m9.5 11.5 2 2 3.5-3.5"/>',
  report: '<path d="M7 3h7l5 5v11a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2Z"/><path d="M14 3v5h5M9 13h6M9 17h4"/>',
  subscription: '<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M3 10h18M7 15h4"/>',
  child: '<circle cx="12" cy="8" r="4"/><path d="M5 21v-1a7 7 0 0 1 14 0v1"/>',
  family: '<circle cx="9" cy="8" r="3.5"/><path d="M3 20v-1a6 6 0 0 1 12 0v1M16 4.8a3.5 3.5 0 0 1 0 6.4M21 20v-1a6 6 0 0 0-4-5.6"/>',
  support: '<path d="M4 14v-2a8 8 0 0 1 16 0v2"/><rect x="3" y="13" width="4" height="6" rx="2"/><rect x="17" y="13" width="4" height="6" rx="2"/><path d="M19 19a4 4 0 0 1-4 3h-2"/>',
  default: '<path d="M18 8a6 6 0 0 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9M10 21h4"/>'
};
NOTICE_ICONS.payment = NOTICE_ICONS.subscription;

function getNotificationIcon(type) {
  return noticeIcon(NOTICE_ICONS[type] || NOTICE_ICONS.default);
}


/* =========================================
   ESCAPE
========================================= */

function escapeNotificationHTML(
  value
) {

  const element =
    document.createElement(
      "div"
    );


  element.textContent =
    String(
      value ?? ""
    );


  return element.innerHTML;
}


/* =========================================
   INITIALIZE UI
========================================= */

document.addEventListener(
  "DOMContentLoaded",
  () => {

    /*
      Every parent page already has
      .topbar.

      We inject notification UI automatically.
    */

    const topbar =
      document.querySelector(
        ".parent-header-actions, .topbar"
      );


    if (!topbar) {

      return;
    }


    /*
      Prevent duplicate bell if the
      script gets loaded more than once.
    */

    if (
      document.getElementById(
        "notificationCenter"
      )
    ) {

      return;
    }


    // =====================================
    // CREATE HTML
    // =====================================

    const center =
      document.createElement(
        "div"
      );


    center.className =
      "notification-center";


    center.id =
      "notificationCenter";


    const bellIcon = '<svg class="notification-line-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><path d="M18 8a6 6 0 0 0-12 0c0 7-3 7-3 9h18c0-2-3-2-3-9M10 21h4M12 2V1"/></svg>';
    center.innerHTML = `
      <button
        type="button"
        class="notification-bell"
        id="notificationBell"
        aria-label="Notifications"
        aria-expanded="false"
        aria-controls="notificationDropdown"
      >
        ${bellIcon}

        <span
          class="notification-badge"
          id="notificationBadge"
          hidden
        >
          0
        </span>
      </button>


      <div
        class="notification-dropdown"
        id="notificationDropdown"
        role="region"
        aria-labelledby="notificationTitle"
        hidden
      >

        <div class="notification-header">
          <h3 id="notificationTitle" data-no-translate>Notifications</h3>
          <button type="button" class="mark-all-button" id="markAllReadButton" data-no-translate>Mark all as read</button>
        </div>
        <div class="notification-list" id="notificationList"></div>

      </div>
    `;


    /*
      Some topbars already contain a
      right-side button/link.

      Bell gets appended after it.
    */

    topbar.appendChild(
      center
    );


    // =====================================
    // ELEMENTS
    // =====================================

    const bell =
      document.getElementById(
        "notificationBell"
      );


    const badge =
      document.getElementById(
        "notificationBadge"
      );


    const dropdown =
      document.getElementById(
        "notificationDropdown"
      );


    const list =
      document.getElementById(
        "notificationList"
      );


    const markAllButton =
      document.getElementById(
        "markAllReadButton"
      );


    // =====================================
    // CURRENT CHILD
    // =====================================

    function getCurrentChildId() {

      return (window.RafiqFamily ? window.RafiqFamily.selected() : RafiqData.getItem('rafiqCurrentChildId'));
    }


    /*
      Global notifications such as
      subscription have no childId.

      Child-specific notifications show
      only for the current child.
    */

    function getVisibleNotifications() {

      const currentChildId =
        getCurrentChildId();


      return getRafiqNotifications()
        .filter(
          notification => {

            return (
              !notification.childId ||
              notification.childId ===
                currentChildId
            );
          }
        );
    }


    // =====================================
    // RENDER
    // =====================================

    function renderNotifications() {

      const notifications =
        getVisibleNotifications();


      const unreadCount =
        notifications.filter(
          notification =>
            !notification.read
        ).length;


      if (
        unreadCount > 0
      ) {

        badge.hidden =
          false;


        badge.textContent =
          unreadCount > 99
            ? "99+"
            : unreadCount;

      } else {

        badge.hidden =
          true;
      }


      markAllButton.style.display =
        unreadCount > 0
          ? ""
          : "none";


      // Written here, not by the site dictionary: some pages open without it.
      const ar = document.documentElement.lang === "ar", title = ar ? "الإشعارات" : "Notifications";
      document.getElementById("notificationTitle").textContent = title;
      bell.setAttribute("aria-label", title);
      markAllButton.textContent = ar ? "تحديد الكل كمقروء" : "Mark all as read";
      list.replaceChildren();

      if (notifications.length === 0) {
        list.innerHTML = `
          <div class="notification-empty" data-no-translate>
            <div class="notification-empty-icon">${bellIcon}</div>
            <strong>${ar ? "ما في إشعارات جديدة." : "You're all caught up."}</strong>
            <p>${ar ? "التحديثات الجديدة بتظهر هون." : "New RAFIQ updates will appear here."}</p>
          </div>
        `;
        return;
      }

      const groups = [
        [ar ? "جديد" : "New", notifications.filter(n => !n.read)],
        [ar ? "قبل هيك" : "Earlier", notifications.filter(n => n.read)]
      ];
      for (const [label, rows] of groups) {
        if (!rows.length) continue;
        const heading = document.createElement("p");
        heading.className = "notification-group";
        heading.dataset.noTranslate = "";
        heading.textContent = label;
        list.append(heading, ...rows.map(noticeRow));
      }
    }

    function noticeRow(notification) {
      const item = document.createElement("button");
      item.type = "button";
      item.className = "notification-item" + (notification.read ? "" : " unread");
      item.dataset.noTranslate = "";
      const type = NOTICE_ICONS[notification.type] ? notification.type : "default";
      const message = noticeText(notification.message, notification.messageAr);
      item.innerHTML = `
        <span class="notification-icon ${type}">${getNotificationIcon(type)}</span>
        <span class="notification-content">
          <strong>${escapeNotificationHTML(noticeText(notification.title, notification.titleAr))}</strong>
          ${message ? "<span class='notification-text'>" + escapeNotificationHTML(message) + "</span>" : ""}
          <span class="notification-time">${getNotificationTimeLabel(notification.createdAt)}</span>
        </span>
        <span class="notification-dot"></span>
      `;
      item.addEventListener("click", () => {
        markAsRead(notification.id);
        if (notification.link) window.location.href = notification.link;
      });
      return item;
    }


    // =====================================
    // MARK ONE
    // =====================================

    function markAsRead(
      notificationId
    ) {

      const notifications =
        getRafiqNotifications();


      const notification =
        notifications.find(
          item =>
            item.id ===
            notificationId
        );


      if (
        notification &&
        !notification.read
      ) {

        notification.read =
          true;


        saveRafiqNotifications(
          notifications
        );
      }
    }


    // =====================================
    // MARK ALL
    // =====================================

    function markAllAsRead() {

      const currentChildId =
        getCurrentChildId();


      const notifications =
        getRafiqNotifications();


      notifications.forEach(
        notification => {

          /*
            Mark:
            - global notifications
            - current child's notifications
          */

          if (
            !notification.childId ||
            notification.childId ===
              currentChildId
          ) {

            notification.read =
              true;
          }

        }
      );


      saveRafiqNotifications(
        notifications
      );
    }


    // =====================================
    // OPEN / CLOSE
    // =====================================

    function openDropdown() {

      // One menu at a time.
      document.querySelectorAll(".parent-navigation details[open]").forEach(menu => { menu.open = false; });
      const children = document.getElementById("childDropdown");
      if (children) children.hidden = true;

      dropdown.hidden =
        false;


      bell.setAttribute(
        "aria-expanded",
        "true"
      );


      renderNotifications();
    }


    function closeDropdown() {

      dropdown.hidden =
        true;


      bell.setAttribute(
        "aria-expanded",
        "false"
      );
    }


    function toggleDropdown() {

      if (
        dropdown.hidden
      ) {

        openDropdown();

      } else {

        closeDropdown();
      }
    }


    // =====================================
    // EVENTS
    // =====================================

    bell.addEventListener(
      "click",
      event => {

        event.stopPropagation();

        toggleDropdown();
      }
    );


    dropdown.addEventListener(
      "click",
      event => {

        event.stopPropagation();
      }
    );


    markAllButton.addEventListener(
      "click",
      markAllAsRead
    );


    document.addEventListener(
      "click",
      () => {

        closeDropdown();
      }
    );


    document.addEventListener(
      "keydown",
      event => {

        if (
          event.key === "Escape"
        ) {

          closeDropdown();
        }
      }
    );


    /*
      Refresh bell immediately after
      another page/component creates
      notification.
    */

    window.addEventListener(
      "rafiqNotificationsChanged",
      renderNotifications
    );


    /*
      Update if RafiqData changes
      from another browser tab.
    */

    window.addEventListener(
      "storage",
      event => {

        if (
          event.key ===
          "rafiqNotifications"
        ) {

          renderNotifications();
        }
      }
    );


    // Another menu opening in the header closes this one; switching the language redraws the list.
    document.querySelectorAll(".parent-navigation details").forEach(menu => menu.addEventListener("toggle", () => { if (menu.open) closeDropdown(); }));
    new MutationObserver(renderNotifications).observe(document.documentElement, { attributes: true, attributeFilter: ["lang"] });


    // INIT

    renderNotifications();

  }
);
