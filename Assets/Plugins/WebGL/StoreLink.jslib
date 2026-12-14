mergeInto(LibraryManager.library, {
    ArmStoreLink: function (urlPtr) {
        var url = UTF8ToString(urlPtr);
        var state = window.__zkStoreLink || (window.__zkStoreLink = { armed: false, url: '', handler: null, cancel: null });

        state.url = url;

        if (state.armed) return;

        var events = ['pointerup', 'touchend', 'click'];
        var cancels = ['pointercancel', 'touchcancel'];

        var disarm = function () {
            state.armed = false;
            for (var i = 0; i < events.length; i++) document.removeEventListener(events[i], state.handler, true);
            for (var j = 0; j < cancels.length; j++) document.removeEventListener(cancels[j], state.cancel, true);
        };

        state.handler = function () {
            disarm();

            var target = state.url;

            if (window.mraid && typeof window.mraid.open === 'function') {
                window.mraid.open(target);
                return;
            }

            var opened = window.open(target, '_blank');
            if (!opened) window.location.href = target;
        };

        state.cancel = disarm;
        state.armed = true;

        for (var i = 0; i < events.length; i++) document.addEventListener(events[i], state.handler, true);
        for (var j = 0; j < cancels.length; j++) document.addEventListener(cancels[j], state.cancel, true);
    }
});
