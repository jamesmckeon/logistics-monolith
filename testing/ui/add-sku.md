## ADD-SKU-TC01: One owner, product lines listed

**Preconditions**

- Signed out of the web app.
- The account to sign in with has `Receiving` or `ApplicationSupport`, and Harrow & Finch Outfitters' owner
  role only.

| Step | Action | Expected result |
|---|---|---|
| 1 | Open the web app and sign in | Add SKU shows below the header, with "Signed in as" and the account's name |
| 2 | Look at Owner | Harrow & Finch Outfitters is chosen already; there's no "Choose an owner" |
| 3 | Open Product line | Harrow & Finch's product lines are listed as "Name (CODE)" |

## ADD-SKU-TC02: Several owners

**Preconditions**
- Signed in with `Receiving` or `ApplicationSupport`, and the owner roles of Harrow & Finch Outfitters and
  one other owner.

| Step | Action | Expected result |
|---|---|---|
| 1 | Open the web app | Owner says "Choose an owner"; the rest of the form and Add SKU are greyed out |
| 2 | Choose the other owner | The form can be used; Product line lists that owner's product lines |
| 3 | Choose a product line and type a SKU code | Both are filled in |
| 4 | Choose Harrow & Finch Outfitters | Product line lists Harrow & Finch's lines and says "Choose a product line"; the SKU code is kept |

## ADD-SKU-TC03: Add a SKU

**Preconditions**
- Signed in with `Receiving` or `ApplicationSupport`, and Harrow & Finch Outfitters' owner role only.

**Test data**

- SKU code: ` uitest-<yyyyMMdd>-<n> `, in lower case with a space before and after.
- Carton quantity 6, pallet quantity 192 (32 cartons).

| Step | Action | Expected result |
|---|---|---|
| 1 | Choose any product line, enter the test data, and answer Yes to Lot-tracked and No to Expiry-tracked | Every field is filled in |
| 2 | Press Add SKU | While it waits, the button says "Adding…" and the form and Owner are greyed out |
| 3 | Wait for the answer | A green banner says "SKU **UITEST-<yyyyMMdd>-<n>** added for Harrow & Finch Outfitters.", in capitals without the spaces |
| 4 | Look at the form | Harrow & Finch Outfitters is still chosen; every other field is empty or unanswered; focus is on Product line |

**Postconditions**
- The SKU is in Harrow & Finch's item master. ADD-SKU-TC04 uses it.

## ADD-SKU-TC04: Already exists

**Preconditions**
- ADD-SKU-TC03 has just been run.
- Signed in with `Receiving` or `ApplicationSupport`, and Harrow & Finch Outfitters' owner role only.

**Test data**
- SKU code: TC03's code in lower case, without spaces.
- Carton quantity 6, pallet quantity 192.

| Step | Action | Expected result |
|---|---|---|
| 1 | Fill in every field with the test data and press Add SKU | A red banner says "The SKU wasn't added. Correct the fields marked below and try again." |
| 2 | Look at SKU code | It says "SKU UITEST-<yyyyMMdd>-<n> already exists." under it; everything entered is kept |
| 3 | Type another character into SKU code | The reason under SKU code goes away |

**Postconditions**
- Nothing is added.

## ADD-SKU-TC05: Refused by an API rule

**Preconditions**
- Signed in with `Receiving` or `ApplicationSupport`, and Harrow & Finch Outfitters' owner role only.

**Test data**
- A new SKU code.
- Carton quantity 6, pallet quantity 200, which isn't a whole number of cartons.

| Step | Action | Expected result |
|---|---|---|
| 1 | Fill in every field with the test data and press Add SKU | A red banner says "The SKU wasn't added. Correct the fields marked below and try again." |
| 2 | Look at Pallet quantity | It says "Pallet quantity must be a whole number of cartons, more than one carton." under it; focus is on Pallet quantity; everything entered is kept |

**Postconditions**
- Nothing is added.

## ADD-SKU-TC06: Throughline doesn't respond

**Preconditions**
- Signed in with `Receiving` or `ApplicationSupport`, and Harrow & Finch Outfitters' owner role only.

| Step | Action | Expected result |
|---|---|---|
| 1 | Fill in every field with a new SKU code | Every field is filled in |
| 2 | In the browser's developer tools, set the Network panel to Offline | — |
| 3 | Press Add SKU | A red banner says "Throughline didn't respond, so the SKU may not have been added. Your entries are kept; try again." with no reference; focus is on Add SKU; everything entered is kept |

## ADD-SKU-TC07: No access

**Preconditions**
- Signed in with an owner role, and neither `Receiving` nor `ApplicationSupport`.

| Step | Action | Expected result |
|---|---|---|
| 1 | Open the web app | "You don't have access to this" and "Ask your administrator if you need it." show below the header, which still shows the account; there's no form |

## ADD-SKU-TC08: Matches the mockup

Compare against the [Add SKU mockup](https://claude.ai/artifact/LsdTxC9ipdvp8AqPB7YSAk). Its colours,
sizes and spacing are only illustration; check content, wording and arrangement.

**Preconditions**
- Signed in with `Receiving` or `ApplicationSupport`, and Harrow & Finch Outfitters' owner role only.

| Step | Action | Expected result |
|---|---|---|
| 1 | At desktop width, bring up each state: the empty form, Required fields empty (press Add SKU with nothing entered), Adding, Added, Refused, and Didn't respond (with the Network panel set to Offline, as in ADD-SKU-TC06) | Each state matches the mockup's |
| 2 | Repeat at phone width (375 px in the browser's device toolbar) | Each state fits the width with no sideways scrolling; the paired fields stack |
