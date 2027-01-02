/*
	Icod.CoreUtils.Shared
	Shared support library for the Icod.CoreUtils command suite.
	Copyright (C) 2026  Timothy J. Bruce <uniblab@hotmail.com>
*/

/*
	This program is free software: you can redistribute it and/or modify
	it under the terms of the GNU Lesser General Public License as published by
	the Free Software Foundation, either version 3 of the License, or
	(at your option) any later version.

	This program is distributed in the hope that it will be useful,
	but WITHOUT ANY WARRANTY; without even the implied warranty of
	MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
	GNU Lesser General Public License for more details.

	You should have received a copy of the GNU Lesser General Public License
	along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

namespace Icod.CoreUtils.Shared.FileSystem;

using Icod.CommandFramework.FileSystem.TransactionalReplacement;

/// <summary>Translates GNU backup control words into the framework's backup modes.</summary>
public static class BackupControl {
	private static readonly (string Name, TransactionalReplacementBackupMode Mode)[] Controls = [
		( Name: "none", Mode: TransactionalReplacementBackupMode.None ),
		( Name: "off", Mode: TransactionalReplacementBackupMode.None ),
		( Name: "simple", Mode: TransactionalReplacementBackupMode.Simple ),
		( Name: "never", Mode: TransactionalReplacementBackupMode.Simple ),
		( Name: "numbered", Mode: TransactionalReplacementBackupMode.Numbered ),
		( Name: "t", Mode: TransactionalReplacementBackupMode.Numbered ),
		( Name: "existing", Mode: TransactionalReplacementBackupMode.Existing ),
		( Name: "nil", Mode: TransactionalReplacementBackupMode.Existing )
	];

	/// <summary>Resolves a control word, optionally accepting a prefix that identifies a single mode.</summary>
	/// <returns>The selected mode, or null for an invalid or ambiguous word.</returns>
	public static TransactionalReplacementBackupMode? Parse( string value, bool allowAbbreviation = false ) {
		ArgumentNullException.ThrowIfNull( value );
		TransactionalReplacementBackupMode? result = null;
		foreach ( var control in Controls ) {
			if ( control.Name == value ) {
				return control.Mode;
			}
			if ( allowAbbreviation && control.Name.StartsWith( value, StringComparison.Ordinal ) ) {
				if ( result.HasValue && result != control.Mode ) {
					return null;
				}
				result = control.Mode;
			}
		}
		return result;
	}

	/// <summary>Maps a command's backup selection to the retention policy for file replacement.</summary>
	public static TransactionalReplacementBackupPolicy CreatePolicy( TransactionalReplacementBackupMode mode, string suffix ) =>
		new() {
			Mode = mode,
			SimpleSuffix = suffix,
			Retention = mode == TransactionalReplacementBackupMode.None
				? TransactionalReplacementBackupRetention.DiscardAfterSuccess
				: TransactionalReplacementBackupRetention.RetainAfterSuccess
		};
}
