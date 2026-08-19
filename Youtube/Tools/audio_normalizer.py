import os
from concurrent.futures import ProcessPoolExecutor, as_completed
from ffmpeg_normalize import FFmpegNormalize

def normalize_single_file(file_path, target_lufs):
    """
    Worker function executed in an isolated process to handle one file.
    """
    dir_name = os.path.dirname(file_path)
    base_name = os.path.basename(file_path)
    temp_output_path = os.path.join(dir_name, f"temp_norm_{base_name}")
    
    # Initialize a localized normalizer context within the worker process
    normalizer = FFmpegNormalize(
        normalization_type="ebu",
        target_level=target_lufs,
        audio_codec="aac",
    )
    
    try:
        normalizer.add_media_file(file_path, temp_output_path)
        normalizer.run_normalization()
        
        # Safely overwrite original file
        os.replace(temp_output_path, file_path)
        return f"SUCCESS: {base_name}"
        
    except Exception as e:
        # Clean up partial temporary file if an error occurs
        if os.path.exists(temp_output_path):
            os.remove(temp_output_path)
        return f"ERROR ({base_name}): {str(e)}"

def batch_normalize_parallel(root_directory, target_lufs=-14.0, max_workers=None):
    """
    Recursively scans directory and distributes files across multiple CPU cores.
    """
    # 1. Gather all MP4 files
    mp4_files = []
    for dirpath, _, filenames in os.walk(root_directory):
        for filename in filenames:
            if filename.lower().endswith(".mp4"):
                mp4_files.append(os.path.join(dirpath, filename))
    
    if not mp4_files:
        print("No MP4 files found in the directory tree.")
        return

    # If max_workers is None, it defaults to your system's CPU count
    print(f"Found {len(mp4_files)} files. Spawning parallel worker pool...")

    # 2. Execute tasks concurrently across a process pool
    with ProcessPoolExecutor(max_workers=max_workers) as executor:
        # Submit all tasks to the queue
        futures = {
            executor.submit(normalize_single_file, path, target_lufs): path 
            for path in mp4_files
        }
        
        # Asynchronously capture results as workers complete their tasks
        for future in as_completed(futures):
            original_path = futures[future]
            try:
                result_message = future.result()
                print(result_message)
            except Exception as exc:
                print(f"Worker generated an unhandled exception for {original_path}: {exc}")

# --- Run the Script ---
if __name__ == "__main__":

    settings = {
        "target": r"C:\Users\sreek\Videos\Kineti-Aero\NACA Airfoils\Audio\Voice\Code\camber-gradient-addition.mp4",
        "target_lufs": -14.0,
        "max_workers": 4
    }

    if os.path.isfile(settings["target"]):
        normalize_single_file(settings["target"], settings["target_lufs"])
    else:
        # max_workers=2 runs 2 video encodes at a time. Leave as None to maximize all CPU cores.
        batch_normalize_parallel(settings["target"], settings["target_lufs"], settings["max_workers"])
