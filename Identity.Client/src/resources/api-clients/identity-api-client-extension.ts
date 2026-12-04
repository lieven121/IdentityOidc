/* oxlint-disable @typescript-eslint/no-explicit-any */
import i18next from 'i18next'
import { useConfigStore } from '@/stores/config'

/*
// i mport { useAlertStore } from '@/stores/alert';
 !
 ! Recreate api client after modifying this file to see changes
 !
 */
export class ClientBase {
  //   private alertStore: any;
  private configStore

  public constructor() {
    this.configStore = useConfigStore()
    // this.alertStore = useAlertStore();
  }

  public getBaseUrl(url: string, defaultUrl: string | undefined | null) {
    return this.configStore.transformBaseUrl(this.configStore.config?.apiUrl ?? defaultUrl ?? url)
  }

  protected async transformOptions(options: RequestInit): Promise<RequestInit> {
    // await this.authStore.getAccessToken()
    options.headers = {
      ...(options.headers as Record<string, string> | undefined),
      'Content-Type': 'application/json',
      // The server answers (and mails) in the current UI language.
      ...(i18next.language ? { 'Accept-Language': i18next.language } : {}),
    }

    return options
  }

  protected async transformResult(
    url: string,
    response: Response,
    processor: (response: Response) => any,
  ) {
    // clone() throws a TypeError if the response body has already been used.
    // In fact, the main reason clone() exists is to allow multiple uses of body objects(when they are one - use only.)
    // https://developer.mozilla.org/en-US/docs/Web/API/Response/clone
    // if (response.status === 403 || response.status === 401) {
    //   if (window.location.pathname !== '/unauthorized') window.location.href = '/unauthorized'
    // } else
    // Errors could be surfaced globally here, e.g. this.alertStore.error(message, 10000).
    return processor(response.clone())
  }
}
