import pandas as pd
import numpy as np

EXPECTED_COLUMNS = [
    "TimeElapsed", 
    "ActiveFireCells", 
    "TotalBurnedCells", 
    "MaxTemperature", 
    "AverageTemperature"
]

def load_simulation_data(file_path: str) -> pd.DataFrame:
    """Loads simulation CSV telemetry data and cleans it."""
    try:
        df = pd.read_csv(file_path)
    except FileNotFoundError:
        raise FileNotFoundError(f"Simulation data file not found at: {file_path}")

    # Verify expected columns exist
    missing_cols = [col for col in EXPECTED_COLUMNS if col not in df.columns]
    if missing_cols:
        raise ValueError(f"Missing expected columns in telemetry data: {missing_cols}")

    # Clean data: Forward-fill any NaN values (e.g., corrupted rows/dropped frames)
    # Drop any remaining NaNs (e.g., if the very first row was completely corrupted)
    df = df.ffill().dropna()
    
    return df

def calculate_ros(df: pd.DataFrame) -> pd.DataFrame:
    """Calculates the Rate of Spread (RoS) based on TotalBurnedCells over TimeElapsed."""
    # Rule 2: Immutable Raw Data - Operate on a copy to prevent modifying the original dataframe reference
    processed_df = df.copy()
    
    time_diff = processed_df['TimeElapsed'].diff()
    burned_diff = processed_df['TotalBurnedCells'].diff()
    
    # Logic Hook 2 & Math Check: Calculate derivative while protecting against division by zero
    # If TimeElapsed duplicate happens (time_diff == 0), set RoS to 0 to prevent NaN/Inf corruption.
    ros = np.where(time_diff == 0, 0.0, burned_diff / time_diff)
    
    processed_df['RateOfSpread'] = ros
    
    # Fill the very first row (which evaluates to NaN during diff()) with 0.0
    processed_df.iloc[0, processed_df.columns.get_loc('RateOfSpread')] = 0.0
    
    # Secondary safety pass for lingering NaNs
    processed_df['RateOfSpread'] = processed_df['RateOfSpread'].fillna(0.0)
    
    return processed_df