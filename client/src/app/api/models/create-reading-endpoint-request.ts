export type CreateReadingEndpointRequest = {
    meterId?: number;
    number: string;
    feedInNumber?: (string) | (null);
    readingDate: string;
  };
