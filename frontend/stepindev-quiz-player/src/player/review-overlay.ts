export type ReviewOverlay =
  | {
      kind: 'wrong';
      variant: 'choice';
      choiceId: string;
      badge: string;
    }
  | {
      kind: 'correct';
      variant: 'choice';
      choiceIds: string[];
    }
  | {
      kind: 'wrong';
      variant: 'text';
      text: string;
      caption: string;
    }
  | {
      kind: 'correct';
      variant: 'text';
      text: string;
    }
  | {
      kind: 'wrong';
      variant: 'order';
      sequence: string[];
      caption: string;
    }
  | {
      kind: 'correct';
      variant: 'order';
      sequence: string[];
    }
  | {
      kind: 'wrong';
      variant: 'matching';
      termMatches: Array<{ text: string; count: number } | null>;
    }
  | {
      kind: 'correct';
      variant: 'matching';
      matches: string[];
    };
