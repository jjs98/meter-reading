import { CommonModule, registerLocaleData } from '@angular/common';
import de from '@angular/common/locales/de';
import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { ChartEvent } from 'chart.js';
import FileSaver from 'file-saver';
import { BaseChartDirective } from 'ng2-charts';

import { ReadingDialogComponent } from '../../components/reading-dialog/reading-dialog.component';
import { TooltipDirective } from '../../directives/tooltip.directive';
import { Meter } from '../../models/meter';
import { Reading } from '../../models/reading';
import { NavigationService } from '../../services/navigation.service';
import { TranslateService } from '../../services/translate.service';
import { DataStore } from '../../store/data.store';

export interface ChartData {
  labels: string[];
  datasets: {
    label: string;
    data: (number | null)[];
    fill: boolean;
    borderColor: string;
  }[];
}

export interface ChartEventData {
  event?: ChartEvent;
  active?: object[];
}

@Component({
  selector: 'app-reading-list',
  standalone: true,
  imports: [
    BaseChartDirective,
    CommonModule,
    FormsModule,
    ReadingDialogComponent,
    TooltipDirective,
  ],
  templateUrl: './reading-list.component.html',
  styleUrls: [],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReadingListComponent implements OnInit {
  private readonly navigationService = inject(NavigationService);
  private readonly activatedRoute = inject(ActivatedRoute);

  private readonly newDialog = viewChild.required(ReadingDialogComponent);
  private readonly editDialog = viewChild.required(ReadingDialogComponent);

  protected readonly dataStore = inject(DataStore);
  protected readonly translations = inject(TranslateService).translations;

  protected valuesCount = signal('12');
  protected readonly valuesCountOptions = ['6', '12', '24', 'max'];
  protected meterId = signal(-1);
  protected meter = signal<Meter | undefined>(undefined);
  protected chartData = computed((): ChartData => {
    // readings are delivered newest first; the chart needs them oldest first
    const readings = [...this.dataStore.readings()].reverse();
    // --primary-color is not defined (empty value rendered black), so use explicit colors
    const color = '#36a2eb';

    const toDeltas = (values: (number | null)[]): (number | null)[] =>
      values.map((value, index): number | null => {
        if (index === 0) return 0;
        const previous = values[index - 1];
        // no value -> no point; missing previous value counts as 0
        return value === null ? null : value - (previous ?? 0);
      });
    const visible = <T>(values: T[]): T[] =>
      this.valuesCount() === 'max' ||
      Number(this.valuesCount()) >= values.length
        ? values.slice(1)
        : values.slice(values.length - Number(this.valuesCount()));

    const datasets: ChartData['datasets'] = [
      {
        label: this.translations.reading_difference(),
        data: visible(
          toDeltas(
            readings.map((reading): number => Number(reading.number ?? 0))
          )
        ),
        fill: false,
        borderColor: color,
      },
    ];

    if (this.meter()?.hasFeedIn) {
      datasets.push({
        label: this.translations.reading_feedInDelta(),
        data: visible(
          toDeltas(
            readings.map((reading): number | null =>
              reading.feedInNumber == null ? null : Number(reading.feedInNumber)
            )
          )
        ),
        fill: false,
        borderColor: '#16a34a',
      });
    }

    return {
      labels: visible(
        readings.map((reading): string =>
          new Date(reading.readingDate).toLocaleDateString()
        )
      ),
      datasets,
    };
  });
  // eslint-disable-next-line @typescript-eslint/explicit-function-return-type
  protected chartOptions = computed(() => ({
    plugins: {
      legend: {
        display: !!this.meter()?.hasFeedIn,
      },
    },
    scales: {
      y: {
        beginAtZero: false,
      },
    },
  }));
  public async ngOnInit(): Promise<void> {
    registerLocaleData(de);
    const meterId = this.activatedRoute.snapshot.url[0].path;
    this.meterId.set(Number(meterId));
    await this.dataStore.refreshReadings(this.meterId());

    const meter = this.dataStore.meters().find((meter): boolean => {
      return meter.id === this.meterId();
    });
    if (!meter) {
      this.meter.set(
        this.dataStore.sharedMeters().find((meter): boolean => {
          return meter.meter.id === this.meterId();
        })?.meter
      );
    } else {
      this.meter.set(meter);
    }
  }

  protected showNewDialog(): void {
    this.newDialog().showDialog();
  }

  protected showEditDialog(reading: Reading): void {
    this.editDialog().showDialog(reading);
  }

  protected navigateBack(): void {
    this.navigationService.navigateBack();
  }

  protected exportExcel(): void {
    import('xlsx').then((xlsx): void => {
      const readings = this.dataStore
        .readings()
        .map((reading): Record<string, string | undefined> => {
          const row: Record<string, string | undefined> = {
            Datum: new Date(reading.readingDate).toLocaleDateString('de-DE', {
              dateStyle: 'medium',
            }),
            Zählerstand: reading.number?.toString().replace('.', ','),
          };
          if (this.meter()?.hasFeedIn) {
            row['Einspeisung'] = reading.feedInNumber
              ?.toString()
              .replace('.', ',');
          }
          return row;
        });
      const worksheet = xlsx.utils.json_to_sheet(readings);
      const workbook = { Sheets: { data: worksheet }, SheetNames: ['data'] };
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      const excelBuffer: any = xlsx.write(workbook, {
        bookType: 'xlsx',
        type: 'array',
      });
      const meter = this.meter();
      let fileName = meter?.location ?? 'Zähler';
      fileName += meter?.addition ? `_${meter?.addition}` : '';
      if (meter?.type !== undefined) {
        switch (meter.type) {
          case 0:
            fileName += '_Strom';
            break;
          case 1:
            fileName += '_Wasser';
            break;
          case 2:
            fileName += '_Gas';
            break;
        }
      }
      this.saveAsExcelFile(excelBuffer, fileName);
    });
  }

  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  private saveAsExcelFile(buffer: any, fileName: string): void {
    const EXCEL_TYPE =
      'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet;charset=UTF-8';
    const EXCEL_EXTENSION = '.xlsx';
    const data: Blob = new Blob([buffer], {
      type: EXCEL_TYPE,
    });
    FileSaver.saveAs(
      data,
      `${fileName}_${new Date().toLocaleDateString()}${EXCEL_EXTENSION}`
    );
  }
}
