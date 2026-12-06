// Copyright (c) ReactiveUI and Contributors. All rights reserved.
// ReactiveUI and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Foundation;

namespace ReactiveUI.Binding.Apple.Tests;

/// <summary>An Objective-C object whose <c>text</c> property raises key-value observing notifications.</summary>
[Register("RxuiBindingKvoModel")]
public sealed class KvoModel : NSObject
{
    /// <summary>The key path of <see cref="Text"/>.</summary>
    internal const string TextKey = "text";

    /// <summary>The backing value of <see cref="Text"/>.</summary>
    private string _text = string.Empty;

    /// <summary>Gets or sets the observed text.</summary>
    /// <remarks>A managed call skips Objective-C dispatch, so the setter raises the notifications itself.</remarks>
    [Export(TextKey)]
    public string Text
    {
        get => _text;
        set
        {
            WillChangeValue(TextKey);
            _text = value;
            DidChangeValue(TextKey);
        }
    }
}
