/* Plus checkout through CliQ (JoPACC sandbox). The server sets the price and talks to JoPACC (shared/cliq-pay.js). */
Object.assign(window.RafiqHomeArabic=window.RafiqHomeArabic||{}, {
 "Payment details": "تفاصيل الدفع",
 "JoPACC sandbox": "بيئة JoPACC التجريبية",
 "Payment goes through CliQ on the JoPACC test environment. No real money moves.": "الدفع بيصير عن طريق كليك (CliQ) على بيئة JoPACC التجريبية. ما في مصاري حقيقية بتتحرك.",
 "Pay with CliQ": "ادفعوا عن طريق كليك",
 "When you press pay, RAFIQ sends the payment request to JoPACC and waits for its confirmation. You do not need to enter card details.": "لما تكبسوا ادفع، رفيق ببعت طلب الدفع لـ JoPACC وبستنى تأكيده. ما بتحتاجوا تدخلوا بيانات بطاقة.",
 "Send the request to CliQ": "إرسال الطلب لكليك",
 "JoPACC confirms the payment": "JoPACC بأكّد الدفع",
 "Your plan is activated": "تفعيل باقتكم",
 "I understand this payment goes through the JoPACC sandbox and no real money moves.": "بفهم إنه هالدفع بيصير على بيئة JoPACC التجريبية وما في مصاري حقيقية بتتحرك.",
 "JoPACC sandbox · no real charge.": "بيئة JoPACC التجريبية · بدون خصم حقيقي.",
 "Sending the request to CliQ...": "عم نبعت الطلب لكليك...",
 "Waiting for JoPACC to confirm...": "عم نستنى تأكيد JoPACC...",
 "Try CliQ payment again": "جرّبوا الدفع بكليك مرة ثانية",
 "Please confirm that you understand this payment goes through the JoPACC sandbox.": "أكّدوا إنكم فاهمين إنه الدفع بيصير على بيئة JoPACC التجريبية.",
 "CliQ confirmed your payment through JoPACC and your family plan has been upgraded.": "كليك أكّد دفعتكم عن طريق JoPACC وصارت باقة عيلتكم Plus.",
 "CliQ (JoPACC sandbox)": "كليك (بيئة JoPACC التجريبية)"
});
document.addEventListener(
  "DOMContentLoaded",
  () => {

    // =========================
    // ELEMENTS
    // =========================

    const paymentView =
      document.getElementById(
        "paymentView"
      );

    const successView =
      document.getElementById(
        "successView"
      );

    const missingPlanView =
      document.getElementById(
        "missingPlanView"
      );


    const childAvatar =
      document.getElementById(
        "childAvatar"
      );

    const childName =
      document.getElementById(
        "childName"
      );

    const childAge =
      document.getElementById(
        "childAge"
      );


    const planName =
      document.getElementById(
        "planName"
      );

    const planPrice =
      document.getElementById(
        "planPrice"
      );

    const totalPrice =
      document.getElementById(
        "totalPrice"
      );

    const billingCycle =
      document.getElementById(
        "billingCycle"
      );


    const cliqSteps =
      document.getElementById(
        "cliqSteps"
      );
    const termsCheckbox =
      document.getElementById(
        "termsCheckbox"
      );

    const paymentError =
      document.getElementById(
        "paymentError"
      );

    const payButton =
      document.getElementById(
        "payButton"
      );


    const paymentReference =
      document.getElementById(
        "paymentReference"
      );

    const successAmount =
      document.getElementById(
        "successAmount"
      );

    const successMethod =
      document.getElementById(
        "successMethod"
      );


    // =========================
    // VIEWS
    // =========================

    function showView(
      target
    ) {

      [
        paymentView,
        successView,
        missingPlanView
      ].forEach(
        view => {

          view.classList.remove(
            "active"
          );

        }
      );


      target.classList.add(
        "active"
      );


      window.scrollTo({
        top: 0,
        behavior: "smooth"
      });
    }


    // =========================
    // CHILD
    // =========================

    function getChildren() {

      try {

        return window.RafiqSetup.readChildren() || [];

      } catch (error) {

        return [];
      }
    }


    const children =
      getChildren();


    if (
      children.length === 0
    ) {

      window.location.href =
        "onboarding.html";

      return;
    }


    const currentChildId =
      (window.RafiqFamily ? window.RafiqFamily.selected() : RafiqData.getItem('rafiqCurrentChildId'));


    const currentChild =
      children.find(
        child =>
          child.id ===
          currentChildId
      ) || children[0];


    function calculateAge(dateString) { return window.RafiqSetup.ageFromBirth(dateString) || {years:NaN,months:NaN,totalMonths:NaN,days:NaN}; }


    function formatAge(age) { return window.RafiqSetup.formatAge(age); }


    const age =
      calculateAge(
        currentChild.dateOfBirth
      );


    childAvatar.textContent =
      currentChild.name
        .charAt(0)
        .toUpperCase();


    childName.textContent =
      currentChild.name;


    childAge.textContent =
      formatAge(age);


    // =========================
    // SELECTED PLAN
    // =========================

    function getSelectedPlan() {

      try {

        return JSON.parse(
          sessionStorage.getItem(
            "rafiqSelectedPlan"
          )
        );

      } catch (error) {

        return null;
      }
    }


    const requestedPlan=getSelectedPlan();
    const selectedPlan=requestedPlan?.id==='plus'?{id:'plus',name:'RAFIQ Plus',price:window.RafiqMembership.config.price,currency:'JOD',billing:'monthly',familyId:requestedPlan.familyId||window.RafiqMembership.familyId()}:null;


    if (!selectedPlan) {

      showView(
        missingPlanView
      );

      return;
    }


    const existingFamily=window.RafiqMembership.state(new Date(),selectedPlan.familyId);
    if(existingFamily.active||!existingFamily.canManage){showView(missingPlanView);const notice=document.createElement('p');notice.textContent=existingFamily.active?'Your family already has an active subscription. No second payment is needed.':'Only the billing manager can purchase or change the family plan.';const back=document.createElement('a');back.href='subscription.html?family='+encodeURIComponent(selectedPlan.familyId);back.textContent='View family subscription';missingPlanView.replaceChildren(notice,back);return;}
    document.querySelectorAll('a[href="subscription.html"]').forEach(link=>link.href='subscription.html?family='+encodeURIComponent(selectedPlan.familyId));
    const familyLabel=document.createElement('p');familyLabel.className='checkout-family';familyLabel.dataset.userContent='';familyLabel.textContent=window.RafiqFamily.user(window.RafiqFamily.family(selectedPlan.familyId).ownerId)?.fullName||'My family';planName.after(familyLabel);
    planName.textContent =
      selectedPlan.name;


    planPrice.textContent =
      `${selectedPlan.price} ${selectedPlan.currency}`;


    totalPrice.textContent =
      `${selectedPlan.price} ${selectedPlan.currency}`;


    billingCycle.textContent =
      selectedPlan.billing === "monthly"
        ? "Monthly"
        : selectedPlan.billing;


    // =========================
    // PAYMENT METHOD
    // =========================

    const selectedMethod = "cliq";
    function clearErrors() {
      paymentError.textContent = "";
    }
    function showStep(step) {
      if (!cliqSteps) return;
      const order = ["sending", "confirming", "paid"];
      cliqSteps.querySelectorAll("li").forEach(item => {
        const at = order.indexOf(item.dataset.step), now = order.indexOf(step);
        item.classList.toggle("is-done", now >= 0 && (at < now || step === "paid"));
        item.classList.toggle("is-current", now >= 0 && at === now && step !== "paid");
      });
    }
    function validatePayment() {
      if (!termsCheckbox.checked) {
        paymentError.textContent =
          "Please confirm that you understand this payment goes through the JoPACC sandbox.";
        return false;
      }
      return true;
    }
    // =========================
    // PAYMENT RECORD
    // =========================

    // The server already recorded the plan after CliQ confirmed it; this keeps the open page in step.
    function activateSubscription(reference) {
      const record=window.RafiqMembership.activate({id:'subscription_'+reference,familyId:selectedPlan.familyId,planName:'RAFIQ Plus',price:window.RafiqMembership.config.price,currency:'JOD',billing:'monthly',paymentReference:reference,paymentMethod:selectedMethod});
      const payments=getPayments();payments.unshift({id:reference,subscriptionId:record.id,familyId:record.familyId,parentId:record.payerId,payerId:record.payerId,type:'subscription',plan:record.planName,amount:record.price,currency:record.currency,method:selectedMethod,status:'paid',createdAt:record.activatedAt});RafiqData.setItem('rafiqPayments',JSON.stringify(payments));
      if(window.createRafiqNotification)window.createRafiqNotification({type:'subscription',title:'Family Plus activated',message:'Your family subscription is active for all linked caregivers.',familyId:record.familyId,link:'subscription.html'});
      return reference;
    }

    function getPayments() {

      try {

        return JSON.parse(
          RafiqData.getItem(
            "rafiqPayments"
          )
        ) || [];

      } catch (error) {

        return [];
      }
    }


    // =========================
    // NOTIFICATION
    // =========================

    function createSubscriptionNotification() {

      let notifications =
        [];


      try {

        notifications =
          JSON.parse(
            RafiqData.getItem(
              "rafiqNotifications"
            )
          ) || [];

      } catch (error) {

        notifications =
          [];
      }


      notifications.unshift({

        id:
          "notification_" +
          Date.now(),

        type:
          "subscription",

        title:
          "RAFIQ Plus activated",

        message:
          "Your RAFIQ Plus subscription is now active.",

        read:
          false,

        createdAt:
          new Date().toISOString()
      });


      RafiqData.setItem(
        "rafiqNotifications",
        JSON.stringify(
          notifications
        )
      );
      
    }


    // =========================
    // PAY
    // =========================

    payButton.addEventListener("click", async () => {
      clearErrors();
      if (!validatePayment()) return;
      payButton.disabled = true;
      payButton.classList.add("processing");
      payButton.textContent = "Sending the request to CliQ...";
      let paid;
      try {
        paid = await window.RafiqCliQ.pay("subscription", selectedPlan.familyId, step => {
          showStep(step);
          if (step === "confirming") payButton.textContent = "Waiting for JoPACC to confirm...";
        });
      } catch (error) {
        showStep("");
        paymentError.textContent = error.message;
        payButton.disabled = false;
        payButton.classList.remove("processing");
        payButton.textContent = "Try CliQ payment again";
        return;
      }
      try { activateSubscription(paid.reference); } catch (error) { /* the server already has the plan; the next page load shows it */ }
      sessionStorage.removeItem("rafiqSelectedPlan");
      paymentReference.textContent = paid.reference;
      successAmount.textContent = `${paid.amount} ${paid.currency}`;
      successMethod.textContent = "CliQ (JoPACC sandbox)";
      showView(successView);
    });

    // =========================
    // SIDEBAR
    // =========================

    const sidebar =
      document.getElementById(
        "sidebar"
      );

    const sidebarOverlay =
      document.getElementById(
        "sidebarOverlay"
      );

    const menuButton =
      document.getElementById(
        "menuButton"
      );

    const sidebarClose =
      document.getElementById(
        "sidebarClose"
      );


    function openSidebar() {

      sidebar.classList.add(
        "open"
      );


      sidebarOverlay.classList.add(
        "show"
      );
    }


    function closeSidebar() {

      sidebar.classList.remove(
        "open"
      );


      sidebarOverlay.classList.remove(
        "show"
      );
    }


    menuButton.addEventListener(
      "click",
      openSidebar
    );


    sidebarClose.addEventListener(
      "click",
      closeSidebar
    );


    sidebarOverlay.addEventListener(
      "click",
      closeSidebar
    );


    // =========================
    // LOGOUT
    // =========================

    document
      .getElementById(
        "logoutButton"
      )
      .addEventListener(
        "click",
        () => {

          window.RafiqLogout();

        }
      );


    // =========================
    // INIT
    // =========================

    showView(
      paymentView
    );

  }
);
