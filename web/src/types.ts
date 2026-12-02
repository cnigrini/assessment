// The shapes the API returns. They match the response records in Annuities.Api.

export type Role = "Adviser" | "Administrator";

export interface User {
  userName: string;
  role: Role;
}

export interface Pricing {
  adviserFee: number;
  netInvestment: number;
  sumAssured: number;
  cplcMonthlyPremium: number;
  cplaPurchasePrice: number;
  incomeAnnuityPurchasePrice: number;
  grossMonthlyIncome: number;
}

export interface Quote {
  id: string;
  productCode: string;
  status: string;
  quoteDate: string;
  expiryDate: string;
  purchaseAmount: number;
  adviserFeeRate: number;
  lives: string;
  livesDatesOfBirth: string[];
  ratesEffectiveFrom: string | null;
  pricing: Pricing | null;
}

export interface Person {
  fullName: string;
  idNumber: string;
  dateOfBirth: string;
}

export interface Requirement {
  id: string;
  type: string;
  personIdNumber: string | null;
  completedOn: string | null;
}

export interface Application {
  id: string;
  quoteId: string;
  newQuoteId: string | null;
  status: string;
  lives: Person[];
  requirements: Requirement[];
  taxNumber: string | null;
  fundsClearedOn: string | null;
  planId: string | null;
}

export interface Cover {
  type: string;
  policyNumber: string;
  monthlyAmount: number;
}

export interface Plan {
  id: string;
  applicationId: string;
  productCode: string;
  status: string;
  lives: Person[];
  taxNumber: string | null;
  sumAssured: number;
  scheduleIssuedOn: string;
  inceptionDate: string;
  covers: Cover[];
}

export interface Remuneration {
  annualPremium: number;
  termYears: number;
  initialCommission: number;
  secondYearCommission: number;
  secondYearCommissionDueOn: string;
  dif: number;
  score: number;
}

export interface Payment {
  paymentReference: string;
  dueMonth: string;
  paymentDate: string;
  ageOnPaymentDate: number;
  grossIncome: number;
  tax: number;
  netIncome: number;
  status: string;
  failureReason: string | null;
}

export interface PlanPayments {
  schedule: {
    annuitantName: string;
    grossMonthlyIncome: number;
    firstPaymentMonth: string;
    hasBankAccount: boolean;
    paymentsStopAfter: string | null;
  };
  payments: Payment[];
}

export interface PaymentRun {
  dueMonth: string;
  paymentDate: string;
  instructionDate: string;
  instructionCount: number;
  totalGross: number;
  totalTax: number;
  totalNet: number;
  plansWithoutBankAccount: number;
  runAt: string;
  startedNow: boolean;
}
