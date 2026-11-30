using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Threading.Tasks.Sources;
using AngleSharp.Dom;
using Bunit;
using Bunit.Rendering;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;

namespace Soenneker.Bradix.Suite.Tests;

public sealed class BradixFormRenderTests : BunitContext
{
    private readonly BunitJSModuleInterop _module;

    public BradixFormRenderTests()
    {
        _module = JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix.js");
        _module.SetupVoid("registerFormRoot", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterFormRoot", _ => true).SetVoidResult();
        _module.SetupVoid("registerLabelTextSelectionGuard", _ => true).SetVoidResult();
        _module.SetupVoid("unregisterLabelTextSelectionGuard", _ => true).SetVoidResult();
        _module.SetupVoid("setFormControlCustomValidity", _ => true).SetVoidResult();
        _module.SetupVoid("clearFormCustomValidity", _ => true).SetVoidResult();
        _module.Setup<bool>("focusServerInvalidFormControl", _ => true).SetResult(true);
        _module.Setup<JsonElement?>("getFormControlValidity", _ => true)
            .SetResult(JsonSerializer.SerializeToElement(new BradixFormValiditySnapshot(), BradixInteropJsonContext.Default.BradixFormValiditySnapshot));
        _module.Setup<JsonElement?>("getFormControlState", _ => true)
            .SetResult(JsonSerializer.SerializeToElement(new BradixFormControlSnapshot(), BradixInteropJsonContext.Default.BradixFormControlSnapshot));

        Services.AddBradixTestInterops();
    }

    [Test]
    public async ValueTask Messages_in_one_field_keep_distinct_ids_and_custom_matchers(CancellationToken cancellationToken)
    {
        var firstCalls = 0;
        var secondCalls = 0;
        var cut = Render<BradixForm>(p => p.AddChildContent(builder =>
        {
            builder.OpenComponent<BradixFormField>(0);
            builder.AddAttribute(1, nameof(BradixFormField.Name), "email");
            builder.AddAttribute(2, nameof(BradixFormField.ChildContent), (RenderFragment)(field =>
            {
                field.OpenComponent<BradixFormControl>(0);
                field.CloseComponent();
                field.OpenComponent<BradixFormMessage>(1);
                field.AddAttribute(2, nameof(BradixFormMessage.ForceMatch), true);
                field.AddAttribute(3, nameof(BradixFormMessage.Match), (Func<string?, BradixFormDataSnapshot, bool>)((_, _) => { firstCalls++; return true; }));
                field.CloseComponent();
                field.OpenComponent<BradixFormMessage>(4);
                field.AddAttribute(5, nameof(BradixFormMessage.ForceMatch), true);
                field.AddAttribute(6, nameof(BradixFormMessage.Match), (Func<string?, BradixFormDataSnapshot, bool>)((_, _) => { secondCalls++; return false; }));
                field.CloseComponent();
            }));
            builder.CloseComponent();
        }));
        var messages = cut.FindAll("span[id]");
        await Assert.That(messages[0].Id).IsNotEqualTo(messages[1].Id);
        await Assert.That(cut.Find("input").GetAttribute("aria-describedby")).Contains(messages[0].Id!);
        await Assert.That(cut.Find("input").GetAttribute("aria-describedby")).Contains(messages[1].Id!);

        await cut.InvokeAsync(() => cut.FindComponent<BradixFormControl>().Instance.HandleControlStateChanged(new BradixFormControlSnapshot()));
        await Assert.That(firstCalls).IsEqualTo(1);
        await Assert.That(secondCalls).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Message_id_changes_replace_accessibility_registration(CancellationToken cancellationToken)
    {
        var cut = RenderForm();
        var message = cut.FindComponent<BradixFormMessage>();
        message.Render(p => p.Add(c => c.ForceMatch, true).Add(c => c.Id, "old-message"));
        message.Render(p => p.Add(c => c.Id, "new-message"));

        await Assert.That(cut.Find("input").GetAttribute("aria-describedby")).IsEqualTo("new-message");
    }

    [Test]
    public async ValueTask Control_name_changes_retarget_invalid_control_lookup(CancellationToken cancellationToken)
    {
        var cut = RenderForm();
        var control = cut.FindComponent<BradixFormControl>();
        control.Render(p => p.Add(c => c.Name, "renamed"));
        int before = _module.Invocations.Count(call => call.Identifier == "getFormControlState");

        await cut.InvokeAsync(() => cut.Instance.HandleInvalidControls(["email", "renamed"]));

        await Assert.That(_module.Invocations.Count(call => call.Identifier == "getFormControlState") - before).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Field_label_and_control_share_generated_relationship_attributes(CancellationToken cancellationToken)
    {
        IRenderedComponent<BradixForm> cut = RenderForm();

        IElement label = cut.Find("label");
        IElement input = cut.Find("input");

        await Assert.That(input.GetAttribute("name")).IsEqualTo("email");
        await Assert.That(label.GetAttribute("for")).IsEqualTo(input.Id);
    }

    [Test]
    public async ValueTask Form_label_forwards_id_and_mouse_down_to_label_primitive(CancellationToken cancellationToken)
    {
        var mouseDownCount = 0;

        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixFormLabel>(0);
            builder.AddAttribute(1, nameof(BradixFormLabel.Id), "email-label");
            builder.AddAttribute(2, nameof(BradixFormLabel.For), "email-input");
            builder.AddAttribute(3, nameof(BradixFormLabel.OnMouseDown), EventCallback.Factory.Create<MouseEventArgs>(this, () => mouseDownCount++));
            builder.AddAttribute(4, nameof(BradixFormLabel.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.AddContent(0, "Email");
            }));
            builder.CloseComponent();
        });

        IElement label = cut.Find("label");
        await Assert.That(label.Id).IsEqualTo("email-label");
        await Assert.That(label.GetAttribute("for")).IsEqualTo("email-input");

        IRenderedComponent<BradixLabel> primitive = cut.FindComponent<BradixLabel>();
        await primitive.Instance.HandleMouseDownFromJs(new BradixDelegatedMouseEvent { Detail = 1 });

        await Assert.That(mouseDownCount).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Invalid_control_registers_message_id_and_invalid_data_attributes(CancellationToken cancellationToken)
    {
        IRenderedComponent<BradixForm> cut = RenderForm();
        IRenderedComponent<BradixFormControl> control = cut.FindComponent<BradixFormControl>();

        await control.Instance.HandleValidityChanged(new BradixFormValiditySnapshot
        {
            Valid = false,
            ValueMissing = true
        });

        await cut.WaitForAssertionAsync(async () =>
        {
            IElement field = cut.Find("div[data-invalid]");
            IElement label = cut.Find("label[data-invalid]");
            IElement input = cut.Find("input");
            IElement message = cut.Find("span[id]");

            await Assert.That(field).IsNotNull();
            await Assert.That(label).IsNotNull();
            await Assert.That(input.GetAttribute("aria-describedby")).IsEqualTo(message.Id);
            await Assert.That(message.TextContent.Trim()).IsEqualTo("This value is missing");
        });
    }

    [Test]
    public async ValueTask Built_in_message_uses_default_copy_for_matching_validity_state(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixForm>(0);
            builder.AddAttribute(1, nameof(BradixForm.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixFormField>(0);
                contentBuilder.AddAttribute(1, nameof(BradixFormField.Name), "website");
                contentBuilder.AddAttribute(2, nameof(BradixFormField.ChildContent), (RenderFragment)(fieldBuilder =>
                {
                    fieldBuilder.OpenComponent<BradixFormControl>(0);
                    fieldBuilder.AddAttribute(1, nameof(BradixFormControl.Type), "url");
                    fieldBuilder.CloseComponent();

                    fieldBuilder.OpenComponent<BradixFormMessage>(2);
                    fieldBuilder.AddAttribute(3, nameof(BradixFormMessage.Match), "typeMismatch");
                    fieldBuilder.CloseComponent();
                }));
                contentBuilder.CloseComponent();
            }));
            builder.CloseComponent();
        });

        IRenderedComponent<BradixFormControl> control = cut.FindComponent<BradixFormControl>();
        await control.Instance.HandleValidityChanged(new BradixFormValiditySnapshot
        {
            Valid = false,
            TypeMismatch = true
        });

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("span[id]").TextContent.Trim()).IsEqualTo("This value does not match the required type");
        });
    }

    [Test]
    public async ValueTask Built_in_valid_message_matches_valid_state(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixForm>(0);
            builder.AddAttribute(1, nameof(BradixForm.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixFormField>(0);
                contentBuilder.AddAttribute(1, nameof(BradixFormField.Name), "email");
                contentBuilder.AddAttribute(2, nameof(BradixFormField.ChildContent), (RenderFragment)(fieldBuilder =>
                {
                    fieldBuilder.OpenComponent<BradixFormControl>(0);
                    fieldBuilder.CloseComponent();

                    fieldBuilder.OpenComponent<BradixFormMessage>(2);
                    fieldBuilder.AddAttribute(3, nameof(BradixFormMessage.Match), "valid");
                    fieldBuilder.AddAttribute(4, nameof(BradixFormMessage.ChildContent), (RenderFragment)(messageBuilder =>
                    {
                        messageBuilder.AddContent(0, "Looks good");
                    }));
                    fieldBuilder.CloseComponent();
                }));
                contentBuilder.CloseComponent();
            }));
            builder.CloseComponent();
        });

        IRenderedComponent<BradixFormControl> control = cut.FindComponent<BradixFormControl>();
        await control.Instance.HandleValidityChanged(new BradixFormValiditySnapshot
        {
            Valid = true
        });

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("span[id]").TextContent.Trim()).IsEqualTo("Looks good");
        });
    }

    [Test]
    public async ValueTask Message_without_match_renders_and_registers_description_immediately(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixForm>(0);
            builder.AddAttribute(1, nameof(BradixForm.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixFormField>(0);
                contentBuilder.AddAttribute(1, nameof(BradixFormField.Name), "email");
                contentBuilder.AddAttribute(2, nameof(BradixFormField.ChildContent), (RenderFragment)(fieldBuilder =>
                {
                    fieldBuilder.OpenComponent<BradixFormControl>(0);
                    fieldBuilder.CloseComponent();

                    fieldBuilder.OpenComponent<BradixFormMessage>(2);
                    fieldBuilder.AddAttribute(3, nameof(BradixFormMessage.ChildContent), (RenderFragment)(messageBuilder =>
                    {
                        messageBuilder.AddContent(0, "Generic message");
                    }));
                    fieldBuilder.CloseComponent();
                }));
                contentBuilder.CloseComponent();
            }));
            builder.CloseComponent();
        });

        await cut.WaitForAssertionAsync(async () =>
        {
            IElement input = cut.Find("input");
            IElement message = cut.Find("span[id]");

            await Assert.That(message.TextContent.Trim()).IsEqualTo("Generic message");
            await Assert.That(input.GetAttribute("aria-describedby")).IsEqualTo(message.Id);
        });
    }

    [Test]
    public async ValueTask Submit_renders_submit_button_type(CancellationToken cancellationToken)
    {
        IRenderedComponent<ContainerFragment> cut = Render(builder =>
        {
            builder.OpenComponent<BradixFormSubmit>(0);
            builder.AddAttribute(1, nameof(BradixFormSubmit.ChildContent), (RenderFragment)(contentBuilder =>
            {
                contentBuilder.AddContent(0, "Send");
            }));
            builder.CloseComponent();
        });

        IElement button = cut.Find("button");
        await Assert.That(button.GetAttribute("type")).IsEqualTo("submit");
        await Assert.That(button.TextContent).IsEqualTo("Send");
    }

    [Test]
    public async ValueTask Custom_sync_matcher_uses_form_data_and_registers_message_description(CancellationToken cancellationToken)
    {
        IRenderedComponent<BradixForm> cut = RenderCustomMessageForm(
            (Func<string?, BradixFormDataSnapshot, bool>)((value, formData) =>
                !string.Equals(value, formData.Get("password"), StringComparison.Ordinal)),
            "Passwords must match.");

        IRenderedComponent<BradixFormControl> control = cut.FindComponent<BradixFormControl>();

        await control.Instance.HandleControlStateChanged(CreateControlSnapshot("mismatch", new BradixFormValiditySnapshot(), new Dictionary<string, string[]>
        {
            ["password"] = ["secret"],
            ["confirmPassword"] = ["mismatch"]
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            IElement input = cut.Find("input");
            IElement message = cut.Find("span[id]");

            await Assert.That(message.TextContent.Trim()).IsEqualTo("Passwords must match.");
            await Assert.That(input.GetAttribute("aria-describedby")).IsEqualTo(message.Id);
        });
    }

    [Test]
    public async ValueTask Custom_async_matcher_displays_default_message_when_matcher_fails(CancellationToken cancellationToken)
    {
        var invocationCount = 0;
        IRenderedComponent<BradixForm> cut = RenderCustomMessageForm((Func<string?, BradixFormDataSnapshot, Task<bool>>)(async (value, _) =>
        {
            invocationCount++;
            await Task.Yield();
            return string.Equals(value, "taken", StringComparison.Ordinal);
        }));

        IRenderedComponent<BradixFormControl> control = cut.FindComponent<BradixFormControl>();

        await control.Instance.HandleControlStateChanged(CreateControlSnapshot("taken", new BradixFormValiditySnapshot(), new Dictionary<string, string[]>
        {
            ["confirmPassword"] = ["taken"]
        }));

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.Find("span[id]").TextContent.Trim()).IsEqualTo("This value is not valid");
        });

        await Assert.That(invocationCount).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Pending_async_matcher_is_observed_when_sync_matcher_reports_an_error(CancellationToken cancellationToken)
    {
        var source = new TrackingValueTaskSource();
        var asyncInvocationCount = 0;
        var syncInvocationCount = 0;
        IRenderedComponent<BradixForm> cut = RenderCustomMatcherForm(
            ("async-message", (Func<string?, BradixFormDataSnapshot, ValueTask<bool>>)((_, _) =>
            {
                asyncInvocationCount++;
                return source.CreateValueTask();
            })),
            ("sync-message", (Func<string?, BradixFormDataSnapshot, bool>)((_, _) =>
            {
                syncInvocationCount++;
                return true;
            })));

        IRenderedComponent<BradixFormControl> control = cut.FindComponent<BradixFormControl>();
        Task validation = control.Instance.HandleControlStateChanged(CreateValidControlSnapshot());

        await validation;
        await Assert.That(asyncInvocationCount).IsEqualTo(1);
        await Assert.That(syncInvocationCount).IsEqualTo(1);

        source.SetResult(false);
        await source.WaitForGetResultAsync();
        await Assert.That(source.GetResultCount).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Pending_async_matchers_are_observed_when_validation_becomes_stale(CancellationToken cancellationToken)
    {
        var firstSource = new TrackingValueTaskSource();
        var secondSource = new TrackingValueTaskSource();
        var firstInvocationCount = 0;
        var secondInvocationCount = 0;
        IRenderedComponent<BradixForm> cut = RenderCustomMatcherForm(
            ("first-message", (Func<string?, BradixFormDataSnapshot, ValueTask<bool>>)((_, _) =>
            {
                firstInvocationCount++;
                return firstSource.CreateValueTask();
            })),
            ("second-message", (Func<string?, BradixFormDataSnapshot, ValueTask<bool>>)((_, _) =>
            {
                secondInvocationCount++;
                return secondSource.CreateValueTask();
            })));

        IRenderedComponent<BradixFormControl> control = cut.FindComponent<BradixFormControl>();
        Task staleValidation = control.Instance.HandleControlStateChanged(CreateValidControlSnapshot());

        await control.Instance.HandleControlStateChanged(CreateControlSnapshot("newer", new BradixFormValiditySnapshot
        {
            Valid = false,
            ValueMissing = true
        }, new Dictionary<string, string[]>()));

        firstSource.SetResult(false);
        secondSource.SetResult(false);
        await staleValidation;

        await Task.WhenAll(firstSource.WaitForGetResultAsync(), secondSource.WaitForGetResultAsync());
        await Assert.That(firstSource.GetResultCount).IsEqualTo(1);
        await Assert.That(secondSource.GetResultCount).IsEqualTo(1);

        await Assert.That(firstInvocationCount).IsEqualTo(1);
        await Assert.That(secondInvocationCount).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Reset_does_not_make_an_old_pending_validation_current_again(CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cut = RenderCustomMessageForm((Func<string?, BradixFormDataSnapshot, Task<bool>>)((_, _) => completion.Task));
        var control = cut.FindComponent<BradixFormControl>();
        Task oldValidation = control.Instance.HandleControlStateChanged(CreateValidControlSnapshot());
        await cut.Find("form").TriggerEventAsync("onreset", EventArgs.Empty);
        await control.Instance.HandleControlStateChanged(CreateControlSnapshot("newer", new BradixFormValiditySnapshot
        {
            Valid = false,
            ValueMissing = true
        }, new Dictionary<string, string[]>()));
        int writes = _module.Invocations.Count(invocation => invocation.Identifier == "setFormControlCustomValidity");
        completion.SetResult(true);
        await oldValidation;
        await Assert.That(_module.Invocations.Count(invocation => invocation.Identifier == "setFormControlCustomValidity")).IsEqualTo(writes);
    }

    [Test]
    public async ValueTask Later_async_matcher_is_observed_when_sibling_faults(CancellationToken cancellationToken)
    {
        var faultedSource = new TrackingValueTaskSource();
        var siblingSource = new TrackingValueTaskSource();
        var faultedInvocationCount = 0;
        var siblingInvocationCount = 0;
        IRenderedComponent<BradixForm> cut = RenderCustomMatcherForm(
            ("faulted-message", (Func<string?, BradixFormDataSnapshot, ValueTask<bool>>)((_, _) =>
            {
                faultedInvocationCount++;
                return faultedSource.CreateValueTask();
            })),
            ("sibling-message", (Func<string?, BradixFormDataSnapshot, ValueTask<bool>>)((_, _) =>
            {
                siblingInvocationCount++;
                return siblingSource.CreateValueTask();
            })));

        IRenderedComponent<BradixFormControl> control = cut.FindComponent<BradixFormControl>();
        Task validation = control.Instance.HandleControlStateChanged(CreateValidControlSnapshot());

        faultedSource.SetException(new InvalidOperationException("matcher failed"));
        siblingSource.SetException(new InvalidOperationException("sibling failed"));

        Exception? validationException = null;
        try
        {
            await validation;
        }
        catch (Exception exception)
        {
            validationException = exception;
        }

        await Task.WhenAll(faultedSource.WaitForGetResultAsync(), siblingSource.WaitForGetResultAsync());
        await Assert.That(faultedSource.GetResultCount).IsEqualTo(1);
        await Assert.That(siblingSource.GetResultCount).IsEqualTo(1);

        await Assert.That(validationException is InvalidOperationException).IsTrue();
        await Assert.That(validationException!.Message).IsEqualTo("matcher failed");
        await Assert.That(faultedInvocationCount).IsEqualTo(1);
        await Assert.That(siblingInvocationCount).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Reset_clears_custom_validity_through_root_interop(CancellationToken cancellationToken)
    {
        IRenderedComponent<BradixForm> cut = RenderForm();

        await cut.Find("form").TriggerEventAsync("onreset", EventArgs.Empty);

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "clearFormCustomValidity")).IsTrue();
        });
    }

    [Test]
    public async ValueTask Submit_and_reset_compose_public_callbacks_with_server_error_clearing(CancellationToken cancellationToken)
    {
        List<string> events = [];

        IRenderedComponent<BradixForm> cut = Render<BradixForm>(parameters => parameters
            .Add(form => form.OnSubmit, EventCallback.Factory.Create<EventArgs>(this, () => events.Add("submit")))
            .Add(form => form.OnReset, EventCallback.Factory.Create<EventArgs>(this, () => events.Add("reset")))
            .Add(form => form.OnClearServerErrors, EventCallback.Factory.Create(this, () => events.Add("clear")))
            .Add(form => form.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BradixFormSubmit>(0);
                builder.AddAttribute(1, nameof(BradixFormSubmit.ChildContent), (RenderFragment)(contentBuilder =>
                {
                    contentBuilder.AddContent(0, "Send");
                }));
                builder.CloseComponent();
            })));

        await cut.Find("form").TriggerEventAsync("onsubmit", EventArgs.Empty);
        await cut.Find("form").TriggerEventAsync("onreset", EventArgs.Empty);

        await Assert.That(events).IsEquivalentTo(["submit", "clear", "reset", "clear"]);
    }

    [Test]
    public async ValueTask Invalid_controls_are_reported_through_public_callback_once_per_field(CancellationToken cancellationToken)
    {
        IReadOnlyList<string>? invalidFields = null;

        IRenderedComponent<BradixForm> cut = Render<BradixForm>(parameters => parameters
            .Add(form => form.OnInvalid, EventCallback.Factory.Create<IReadOnlyList<string>>(this, fields => invalidFields = fields))
            .Add(form => form.ChildContent, (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixFormField>(0);
                contentBuilder.AddAttribute(1, nameof(BradixFormField.Name), "email");
                contentBuilder.AddAttribute(2, nameof(BradixFormField.ChildContent), (RenderFragment)(fieldBuilder =>
                {
                    fieldBuilder.OpenComponent<BradixFormControl>(0);
                    fieldBuilder.CloseComponent();
                }));
                contentBuilder.CloseComponent();
            })));

        await cut.Instance.HandleInvalidControls(["email", "email"]);

        await Assert.That(invalidFields).IsNotNull();
        await Assert.That(invalidFields!).IsEquivalentTo(["email"]);
    }

    [Test]
    public async ValueTask Server_invalid_control_requests_focus_bridge_on_render(CancellationToken cancellationToken)
    {
        Render<BradixForm>(parameters => parameters
            .Add(form => form.ChildContent, (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixFormField>(0);
                contentBuilder.AddAttribute(1, nameof(BradixFormField.Name), "username");
                contentBuilder.AddAttribute(2, nameof(BradixFormField.ServerInvalid), true);
                contentBuilder.AddAttribute(3, nameof(BradixFormField.ChildContent), (RenderFragment)(fieldBuilder =>
                {
                    fieldBuilder.OpenComponent<BradixFormControl>(0);
                    fieldBuilder.CloseComponent();
                }));
                contentBuilder.CloseComponent();
            })));

        await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "focusServerInvalidFormControl")).IsTrue();
    }

    [Test]
    public async ValueTask Input_event_clears_custom_validity_before_commit(CancellationToken cancellationToken)
    {
        IRenderedComponent<BradixForm> cut = RenderForm();
        IElement control = cut.Find("input");
        IRenderedComponent<BradixFormControl> controlComponent = cut.FindComponent<BradixFormControl>();

        await controlComponent.Instance.HandleValidityChanged(new BradixFormValiditySnapshot
        {
            Valid = false,
            ValueMissing = true
        });

        await Assert.That(cut.FindAll("span[id]")).HasSingleItem();

        await control.InputAsync("hello@example.com");

        await cut.WaitForAssertionAsync(async () =>
        {
            await Assert.That(cut.FindAll("span[id]")).IsEmpty();
        });

        await Assert.That(_module.Invocations.Any(invocation => invocation.Identifier == "setFormControlCustomValidity")).IsTrue();
    }

    [Test]
    public async ValueTask Force_matched_message_retargets_aria_describedby_when_name_changes(CancellationToken cancellationToken)
    {
        IRenderedComponent<TargetedMessageHost> cut = Render<TargetedMessageHost>();
        IReadOnlyList<IElement> inputs = cut.FindAll("input");
        IElement message = cut.Find("span[id]");

        await Assert.That(inputs[0].GetAttribute("aria-describedby")).IsEqualTo(message.Id);
        await Assert.That(inputs[1].GetAttribute("aria-describedby")).IsNull();

        await cut.Find("button").ClickAsync();

        await cut.WaitForAssertionAsync(async () =>
        {
            IReadOnlyList<IElement> updatedInputs = cut.FindAll("input");
            IElement updatedMessage = cut.Find("span[id]");

            await Assert.That(updatedInputs[0].GetAttribute("aria-describedby")).IsNull();
            await Assert.That(updatedInputs[1].GetAttribute("aria-describedby")).IsEqualTo(updatedMessage.Id);
        });
    }

    private IRenderedComponent<BradixForm> RenderForm()
    {
        return Render<BradixForm>(parameters => parameters
            .Add(form => form.ChildContent, (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixFormField>(0);
                contentBuilder.AddAttribute(1, nameof(BradixFormField.Name), "email");
                contentBuilder.AddAttribute(2, nameof(BradixFormField.ChildContent), (RenderFragment)(fieldBuilder =>
                {
                    fieldBuilder.OpenComponent<BradixFormLabel>(0);
                    fieldBuilder.AddAttribute(1, nameof(BradixFormLabel.ChildContent), (RenderFragment)(labelBuilder =>
                    {
                        labelBuilder.AddContent(0, "Email");
                    }));
                    fieldBuilder.CloseComponent();

                    fieldBuilder.OpenComponent<BradixFormControl>(2);
                    fieldBuilder.AddAttribute(3, nameof(BradixFormControl.Type), "email");
                    fieldBuilder.CloseComponent();

                    fieldBuilder.OpenComponent<BradixFormMessage>(4);
                    fieldBuilder.AddAttribute(5, nameof(BradixFormMessage.Match), "valueMissing");
                    fieldBuilder.CloseComponent();
                }));
                contentBuilder.CloseComponent();
            })));
    }

    private IRenderedComponent<BradixForm> RenderCustomMessageForm(object matcher, string? messageContent = null)
    {
        return Render<BradixForm>(parameters => parameters
            .Add(form => form.ChildContent, (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixFormField>(0);
                contentBuilder.AddAttribute(1, nameof(BradixFormField.Name), "confirmPassword");
                contentBuilder.AddAttribute(2, nameof(BradixFormField.ChildContent), (RenderFragment)(fieldBuilder =>
                {
                    fieldBuilder.OpenComponent<BradixFormControl>(0);
                    fieldBuilder.AddAttribute(1, nameof(BradixFormControl.Type), "password");
                    fieldBuilder.CloseComponent();

                    fieldBuilder.OpenComponent<BradixFormMessage>(2);
                    fieldBuilder.AddAttribute(3, nameof(BradixFormMessage.Match), matcher);
                    if (messageContent is not null)
                    {
                        fieldBuilder.AddAttribute(4, nameof(BradixFormMessage.ChildContent), (RenderFragment)(messageBuilder =>
                        {
                            messageBuilder.AddContent(0, messageContent);
                        }));
                    }

                    fieldBuilder.CloseComponent();
                }));
                contentBuilder.CloseComponent();
            })));
    }

    private IRenderedComponent<BradixForm> RenderCustomMatcherForm(params (string Id, object Matcher)[] matchers)
    {
        return Render<BradixForm>(parameters => parameters
            .Add(form => form.ChildContent, (RenderFragment)(contentBuilder =>
            {
                contentBuilder.OpenComponent<BradixFormField>(0);
                contentBuilder.AddAttribute(1, nameof(BradixFormField.Name), "confirmPassword");
                contentBuilder.AddAttribute(2, nameof(BradixFormField.ChildContent), (RenderFragment)(fieldBuilder =>
                {
                    fieldBuilder.OpenComponent<BradixFormControl>(0);
                    fieldBuilder.AddAttribute(1, nameof(BradixFormControl.Type), "password");
                    fieldBuilder.CloseComponent();

                    var sequence = 2;
                    foreach ((string id, object matcher) in matchers)
                    {
                        fieldBuilder.OpenComponent<BradixFormMessage>(sequence++);
                        fieldBuilder.AddAttribute(sequence++, nameof(BradixFormMessage.Id), id);
                        fieldBuilder.AddAttribute(sequence++, nameof(BradixFormMessage.Match), matcher);
                        fieldBuilder.CloseComponent();
                    }
                }));
                contentBuilder.CloseComponent();
            })));
    }

    private static BradixFormControlSnapshot CreateValidControlSnapshot()
    {
        return CreateControlSnapshot("value", new BradixFormValiditySnapshot(), new Dictionary<string, string[]>
        {
            ["confirmPassword"] = ["value"]
        });
    }

    private static BradixFormControlSnapshot CreateControlSnapshot(string value, BradixFormValiditySnapshot validity, Dictionary<string, string[]> formValues)
    {
        return new BradixFormControlSnapshot
        {
            Value = value,
            Validity = validity,
            FormData = new BradixFormDataSnapshot
            {
                Values = formValues
            }
        };
    }

    private sealed class TrackingValueTaskSource : IValueTaskSource<bool>
    {
        private ManualResetValueTaskSourceCore<bool> _source = new()
        {
            RunContinuationsAsynchronously = true
        };

        private readonly TaskCompletionSource _getResultObserved = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _getResultCount;

        public int GetResultCount => Volatile.Read(ref _getResultCount);

        public ValueTask<bool> CreateValueTask() => new(this, _source.Version);

        public Task WaitForGetResultAsync() => _getResultObserved.Task.WaitAsync(TimeSpan.FromSeconds(5));

        public void SetResult(bool result) => _source.SetResult(result);

        public void SetException(Exception exception) => _source.SetException(exception);

        public bool GetResult(short token)
        {
            Interlocked.Increment(ref _getResultCount);
            _getResultObserved.TrySetResult();
            return _source.GetResult(token);
        }

        public ValueTaskSourceStatus GetStatus(short token) => _source.GetStatus(token);

        public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
        {
            _source.OnCompleted(continuation, state, token, flags);
        }
    }

}
