// Show/hide the organization fields on the register screen.
document.addEventListener('DOMContentLoaded', function () {
  var radios = document.querySelectorAll('input[name="AccountType"]');
  var org = document.getElementById('org-fields');
  function sync() {
    if (!org) return;
    var checked = document.querySelector('input[name="AccountType"]:checked');
    org.classList.toggle('hidden', !checked || checked.value === 'Individual');
  }
  radios.forEach(function (r) { r.addEventListener('change', sync); });
  sync();
});

// "Ignore" on dashboard cards just hides the card for this visit.
document.addEventListener('click', function (e) {
  var b = e.target.closest('[data-dismiss]');
  if (!b) return;
  var card = b.closest('[data-dismissable]');
  if (card) card.classList.add('hidden');
});
