import pytest
import pandas as pd
import numpy as np
from data_processor import load_simulation_data, calculate_ros

def test_target1_ingestion_validation(tmp_path):
    """Target 1: Validates that corrupted rows are handled without crashing."""
    csv_path = tmp_path / "corrupted_log.csv"
    
    # Create a dummy CSV with a missing MaxTemperature in the second row
    csv_content = (
        "TimeElapsed,ActiveFireCells,TotalBurnedCells,MaxTemperature,AverageTemperature\n"
        "0.0,0,0,20.0,20.0\n"
        "1.0,5,10,,150.0\n" 
        "2.0,10,25,500.0,250.0\n"
    )
    csv_path.write_text(csv_content)
    
    df = load_simulation_data(str(csv_path))
    
    assert not df.isnull().values.any(), "DataFrame should not contain any NaN values."
    assert df.iloc[1]['MaxTemperature'] == 20.0, "Missing value should have been interpolated using forward-fill (ffill)."
    assert len(df) == 3, "All rows should be retained after cleaning."

def test_target2_ros_mathematical_accuracy():
    """Target 2: Validates the Rate of Spread derivative calculation."""
    data = {
        "TimeElapsed": [0.0, 1.0, 2.0, 3.0],
        "TotalBurnedCells": [0, 5, 15, 30]
    }
    df = pd.DataFrame(data)
    
    processed_df = calculate_ros(df)
    expected_ros = [0.0, 5.0, 10.0, 15.0]
    
    np.testing.assert_array_almost_equal(
        processed_df['RateOfSpread'].values, 
        expected_ros, 
        err_msg="Calculated RateOfSpread derivative does not match expected mathematical values."
    )

def test_ros_handles_division_by_zero():
    data = {
        "TimeElapsed": [0.0, 1.0, 1.0, 2.0], # Duplicate time elapsed to force division by zero
        "TotalBurnedCells": [0, 5, 10, 20]
    }
    processed_df = calculate_ros(pd.DataFrame(data))
    assert not processed_df['RateOfSpread'].isin([np.inf, -np.inf]).any(), "Should handle division by zero safely without Inf."