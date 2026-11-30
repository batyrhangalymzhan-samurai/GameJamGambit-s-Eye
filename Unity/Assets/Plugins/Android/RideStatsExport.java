package game.horse.stats;

import android.app.Activity;
import android.app.Fragment;
import android.app.FragmentManager;
import android.content.ActivityNotFoundException;
import android.content.Context;
import android.content.Intent;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.widget.Toast;

import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.OutputStream;

@SuppressWarnings("deprecation")
public final class RideStatsExport extends Fragment {
    private static final String TAG = "horse.ride.stats.export";
    private static final String SOURCE = "source";
    private static final int CREATE_DOCUMENT = 1;

    public static void open(Activity activity, String source) {
        activity.runOnUiThread(() -> {
            if (activity.isFinishing()) return;
            FragmentManager manager = activity.getFragmentManager();
            if (manager.isStateSaved() || manager.findFragmentByTag(TAG) != null) return;

            RideStatsExport exporter = new RideStatsExport();
            Bundle arguments = new Bundle();
            arguments.putString(SOURCE, source);
            exporter.setArguments(arguments);
            manager.beginTransaction().add(exporter, TAG).commitNow();

            Intent intent = new Intent(Intent.ACTION_CREATE_DOCUMENT);
            intent.addCategory(Intent.CATEGORY_OPENABLE);
            intent.setType("application/json");
            intent.putExtra(Intent.EXTRA_TITLE, new File(source).getName());
            try {
                exporter.startActivityForResult(intent, CREATE_DOCUMENT);
            } catch (ActivityNotFoundException exception) {
                manager.beginTransaction().remove(exporter).commitAllowingStateLoss();
                Toast.makeText(activity, "Окно сохранения недоступно", Toast.LENGTH_SHORT).show();
            }
        });
    }

    @Override
    public void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        if (request != CREATE_DOCUMENT) return;
        Context context = getActivity().getApplicationContext();
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
        if (result != Activity.RESULT_OK || data == null || data.getData() == null) return;

        String source = getArguments().getString(SOURCE);
        new Thread(() -> {
            try (FileInputStream input = new FileInputStream(source);
                 OutputStream output = context.getContentResolver().openOutputStream(data.getData(), "wt")) {
                if (output == null) throw new IOException("Document has no output stream");
                byte[] buffer = new byte[8192];
                int size;
                while ((size = input.read(buffer)) != -1) output.write(buffer, 0, size);
            } catch (IOException | SecurityException exception) {
                showResult(context, "Не удалось экспортировать статистику");
                return;
            }
            showResult(context, "Статистика сохранена");
        }, "Ride stats export").start();
    }

    private static void showResult(Context context, String message) {
        new Handler(Looper.getMainLooper()).post(() ->
            Toast.makeText(context, message, Toast.LENGTH_SHORT).show()
        );
    }
}
