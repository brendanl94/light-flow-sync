import { onTv, packageId } from '../platform';
import type { Pairs } from './protocol';

declare const tizen: any;

export interface Transport {
  /** One request, one reply. Rejects when the service does not answer. */
  send(request: Pairs): Promise<Pairs>;
}

const OPERATION = 'http://tizen.org/appcontrol/operation/default';
// The first request starts the service, which takes about 2.5 s on a 2024 TV.
const TIMEOUT_MS = 8000;

/** Application control to the service in this package. The service checks the caller. */
export class TizenTransport implements Transport {
  private readonly serviceId = packageId() + '.service';

  send(request: Pairs): Promise<Pairs> {
    return new Promise((resolve, reject) => {
      const timer = window.setTimeout(() => reject(new Error('The sync service did not answer.')), TIMEOUT_MS);
      const fail = (message: string) => {
        window.clearTimeout(timer);
        reject(new Error(message));
      };
      try {
        const data = Object.keys(request).map((key) => new tizen.ApplicationControlData(key, [request[key]]));
        const control = new tizen.ApplicationControl(OPERATION, null, null, null, data);
        tizen.application.launchAppControl(
          control,
          this.serviceId,
          () => undefined,
          (err: any) => fail('Could not reach the sync service (' + ((err && err.name) || 'error') + ').'),
          {
            onsuccess: (items: any[]) => {
              window.clearTimeout(timer);
              const reply: Pairs = {};
              for (const item of items || []) reply[String(item.key)] = (item.value || []).join('');
              resolve(reply);
            },
            onfailure: () => fail('The sync service refused the request.'),
          },
        );
      } catch (err) {
        fail('Could not reach the sync service (' + String(err) + ').');
      }
    });
  }
}

export function hasService(): boolean {
  return onTv;
}
