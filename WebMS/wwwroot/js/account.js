// account.js


(function () {
    const step1Box = document.getElementById('registerStep1');
    const step2Form = document.getElementById('registerStep2Form');
    const cardTitle = document.getElementById('registerCardTitle');
    const step1Email = document.getElementById('step1Email');
    const step2Email = document.getElementById('step2Email');
    const step2Name = document.getElementById('step2Name');
    const emailError = document.getElementById('step1EmailError');
    const btnNext = document.getElementById('btnNextStep');
    const btnBack = document.getElementById('btnBackStep');

    async function goToStep2() {
        const emailVal = step1Email.value.trim();
        emailError.textContent = '';

        if (!emailVal) {
            emailError.textContent = 'Please enter your email address.';
            step1Email.focus();
            return;
        }

        btnNext.disabled = true;
        btnNext.textContent = 'CHECKING...';

        try {
            const res = await fetch('/Account/CheckEmailJson?email=' + encodeURIComponent(emailVal));
            const data = await res.json();

            if (!data.valid) {
                emailError.textContent = data.message || 'Invalid email address.';
                step1Email.focus();
            } else {
                step2Email.value = data.email;
                step1Box.style.display = 'none';
                step2Form.style.display = 'block';
                cardTitle.textContent = 'Create Account';
                step2Name.focus();
            }
        } catch (e) {
            emailError.textContent = 'Unable to verify email. Please try again.';
        } finally {
            btnNext.disabled = false;
            btnNext.textContent = 'NEXT';
        }
    }

    btnNext.addEventListener('click', goToStep2);

    step1Email.addEventListener('keydown', function (e) {
        if (e.key === 'Enter') {
            e.preventDefault();
            goToStep2();
        }
    });

    btnBack.addEventListener('click', function () {
        step2Form.style.display = 'none';
        step1Box.style.display = 'block';
        cardTitle.textContent = 'Register';
        step1Email.focus();
    });


    /* -- Forgot Password ----------------------------------------- */
    const form = document.getElementById('forgotPasswordForm');
    const btn = document.getElementById('btnSendReset');
    if (form && btn) {
        form.addEventListener('submit', function () {
            btn.disabled = true;
            btn.textContent = 'SENDING...';
        });
    }

    const otpInput = document.getElementById('otpInput');
    if (otpInput) {
        otpInput.addEventListener('input', function () {
            this.value = this.value.replace(/\D/g, '').slice(0, 6);
        });
    }

})();
