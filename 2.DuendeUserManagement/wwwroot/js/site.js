import Tags from "../lib/bootstrap5-tags/tags.js";

$(function() {
  $('[data-confirm]').on('click', function() {
    return confirm($(this).data('confirm'));
  });

  $('form :input').on('change', function () {
    $(this).closest('form').attr('data-changed', 'true');
  });

  $('[data-unsaved]').on('click', function () {
    let changed = $(this).closest('form').attr('data-changed');
    let message = $(this).data('unsaved');
    if (changed) {
      return confirm(message);
    }
    return true;
  });

  $('[data-sidebar-toggle]').on('click', function () {
    const collapsed = document.body.classList.toggle('sidebar-collapsed');
    const label = collapsed ? 'Expand navigation' : 'Collapse navigation';
    $(this).attr({ 'aria-label': label, title: label });
    $(this).find('.nav-label').text(collapsed ? 'Expand' : 'Collapse');
    document.cookie = `sidebar=${collapsed ? 'collapsed' : 'expanded'}; path=/; max-age=31536000; samesite=lax`;
  });

  Tags.init();
});

// The handlers below are delegated and keyed on data attributes, so they do nothing on pages
// without the matching elements. They live here (not in inline <script> blocks) because the
// Content-Security-Policy sent by [SecurityHeaders] does not allow inline scripts.

// Announces a message to screen readers through a shared visually-hidden live region.
function announce(message) {
  let region = document.getElementById('sr-announcer');
  if (!region) {
    region = document.createElement('div');
    region.id = 'sr-announcer';
    region.className = 'visually-hidden';
    region.setAttribute('role', 'status');
    region.setAttribute('aria-live', 'polite');
    document.body.appendChild(region);
  }
  region.textContent = '';
  setTimeout(() => { region.textContent = message; }, 50);
}

// Copy the value of the input named by data-copy-target to the clipboard.
document.addEventListener('click', async (event) => {
  const button = event.target.closest('[data-copy-target]');
  if (!button) {
    return;
  }

  const input = document.getElementById(button.dataset.copyTarget);
  if (!input) {
    return;
  }

  try {
    await navigator.clipboard.writeText(input.value);
    const originalHtml = button.innerHTML;
    button.innerHTML = '<i class="bi bi-clipboard-check"></i> Copied!';
    announce('Copied to clipboard');
    setTimeout(() => { button.innerHTML = originalHtml; }, 2000);
  } catch {
    input.select();
    document.execCommand('copy');
  }
});

// Collapse toggles with data-collapse-show-text / data-collapse-hide-text swap their label and
// aria-expanded as the target collapses. Bootstrap's collapse events bubble.
function syncCollapseToggles(event, expanded) {
  const target = event.target;
  if (!target || !target.id) {
    return;
  }

  document.querySelectorAll(`[data-bs-toggle="collapse"][data-bs-target="#${CSS.escape(target.id)}"]`).forEach((toggle) => {
    const text = expanded ? toggle.dataset.collapseHideText : toggle.dataset.collapseShowText;
    if (text) {
      toggle.textContent = text;
    }
    toggle.setAttribute('aria-expanded', expanded ? 'true' : 'false');
  });
}
document.addEventListener('shown.bs.collapse', (event) => syncCollapseToggles(event, true));
document.addEventListener('hidden.bs.collapse', (event) => syncCollapseToggles(event, false));

// Passkey buttons. The ceremony functions (authenticateWithDiscoverablePasskey, registerPasskey)
// are globals defined by the passkeys script (/passkeys/js), which is loaded as a classic script
// and may run after this module, so they are looked up at click time.
function setPasskeyStatus(button, message) {
  const status = document.getElementById(button.dataset.passkeyStatus);
  if (status) {
    status.textContent = message;
  }
}

// Only same-site relative paths are followed.
function safeLocalUrl(url) {
  return url && url.startsWith('/') && !url.startsWith('//') && !url.startsWith('/\\') ? url : '/';
}

function passkeyCallbacks(button, extra) {
  return {
    ...extra,
    onSuccess: () => { window.location.href = safeLocalUrl(button.dataset.returnUrl); },
    onError: (message) => setPasskeyStatus(button, message)
  };
}

document.addEventListener('click', (event) => {
  const signIn = event.target.closest('[data-passkey-signin]');
  if (signIn) {
    if (typeof window.authenticateWithDiscoverablePasskey === 'function') {
      window.authenticateWithDiscoverablePasskey(passkeyCallbacks(signIn, {
        onStart: () => setPasskeyStatus(signIn, 'Waiting for your passkey...')
      }));
    }
    return;
  }

  const register = event.target.closest('[data-passkey-register]');
  if (register && typeof window.registerPasskey === 'function') {
    window.registerPasskey(null, passkeyCallbacks(register, {
      onStart: () => setPasskeyStatus(register, 'Starting passkey registration...'),
      onWaitingForAuthenticator: () => setPasskeyStatus(register, 'Follow your device\'s prompt to continue.')
    }));
  }
});

