
export type FieldError = {
    email? : string,
    phone? : string,
    password? : string
}

export function validateRegister(email:string,
    phone:string,
    password:string
) : FieldError
{
    const errors : FieldError={}

    if(!email.trim() && !phone.trim())
    {
        errors.email  = 'Email or Phone is required.'
    }

    if(email.trim() && !email.includes('@'))
    {
        errors.email ='Enter valid email'
    }

    if(!password)
    {
        errors.password ='Password is required.'
    }else if(password.length < 8)
    {
        errors.password = 'Password must be at least 8 characters.'
    }

    return errors

}

export function validateLogin(
    email:string,
    password:string
):FieldError
{
    const errors : FieldError = {}
    if(!email.trim())
    {
        errors.email ='email or Phone is required.'
    }
    return errors
}