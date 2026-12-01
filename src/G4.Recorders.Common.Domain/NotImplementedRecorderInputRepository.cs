using G4.Recorders.Common.Domain.Models;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace G4.Recorders.Common.Domain
{
    /// <summary>
    /// Stands in for the input tools on a recorder that has not solved input on its target surface yet.
    /// </summary>
    /// <remarks>
    /// The tools stay listed, so every recorder publishes the same contract, and each call throws
    /// <see cref="NotImplementedException"/> with a message that names the action and the recorder. The contract
    /// routes answer that as "not implemented" and the tool endpoint as a tool error. Nothing is injected anywhere.
    /// </remarks>
    /// <param name="kind">The recorder family named in the messages, such as <c>chromium</c>.</param>
    public sealed class NotImplementedRecorderInputRepository(string kind) : IRecorderInputRepository
    {
        #region *** Fields       ***
        // Names the recorder family in every refusal.
        private readonly string _kind = kind;
        #endregion

        #region *** Properties   ***
        /// <inheritdoc />
        public bool Enabled => true;
        #endregion

        #region *** Methods      ***
        /// <inheritdoc />
        public Task<RecorderInputResultModel> InvokePointerClickAsync(RecorderPointerClickModel click, CancellationToken cancellationToken)
        {
            throw NewException(instance: this, action: RecorderInputActions.PointerClick);
        }

        /// <inheritdoc />
        public Task<RecorderInputResultModel> InvokePointerDragAsync(RecorderPointModel from, RecorderPointModel to, CancellationToken cancellationToken)
        {
            throw NewException(instance: this, action: RecorderInputActions.PointerDrag);
        }

        /// <inheritdoc />
        public Task<RecorderInputResultModel> InvokePointerScrollAsync(RecorderPointModel point, int notches, CancellationToken cancellationToken)
        {
            throw NewException(instance: this, action: RecorderInputActions.PointerScroll);
        }

        /// <inheritdoc />
        public Task<RecorderInputResultModel> SendKeyboardKeysAsync(IReadOnlyList<string> keys, CancellationToken cancellationToken)
        {
            throw NewException(instance: this, action: RecorderInputActions.KeyboardKeys);
        }

        /// <inheritdoc />
        public Task<RecorderInputResultModel> SendKeyboardTextAsync(string text, CancellationToken cancellationToken)
        {
            throw NewException(instance: this, action: RecorderInputActions.KeyboardText);
        }

        // Builds the refusal of one input action, naming the action and the recorder so the caller knows which
        // part of the contract is missing.
        private static NotImplementedException NewException(NotImplementedRecorderInputRepository instance, string action)
        {
            var message = $"The '{action}' input action is not implemented for the {instance._kind} recorder surface yet.";

            return new NotImplementedException(message);
        }
        #endregion
    }
}
