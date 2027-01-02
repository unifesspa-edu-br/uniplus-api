namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using System.Text.Json;

using AwesomeAssertions;

using FluentValidation;
using FluentValidation.Results;

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;

public sealed class GlobalExceptionMiddlewareTests
{
    private const string BaseUriDoCatalogo = MiddlewareDeErrosDeTeste.BaseUriDoCatalogo;

    // ─── Fluxo sem exceção ─────────────────────────────────────────────────

    [Fact]
    public async Task InvokeAsync_SemExcecao_DevePassarParaProximoMiddleware()
    {
        bool proximoChamado = false;
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
        {
            proximoChamado = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(MiddlewareDeErrosDeTeste.CriarContexto());

        proximoChamado.Should().BeTrue();
    }

    // ─── ValidationException → 422 ────────────────────────────────────────

    [Fact]
    public async Task InvokeAsync_ComValidationException_DeveRetornar422()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw ExcecaoDeValidacao(ComandoValido() with { Email = "invalido" }));

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task InvokeAsync_ComValidationException_ContentTypeDeveSerApplicationProblemJson()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw ExcecaoDeValidacao(ComandoValido() with { Nome = "" }));

        await middleware.InvokeAsync(context);

        context.Response.ContentType.Should().Contain("application/problem+json");
    }

    [Fact]
    public async Task InvokeAsync_ComValidationException_DeveConterArrayDeErrorsNoFormato()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw ExcecaoDeValidacao(ComandoValido() with { Email = "invalido" }));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        JsonElement errors = doc.RootElement.GetProperty("errors");
        errors.GetArrayLength().Should().Be(1);

        JsonElement primeiro = errors[0];
        primeiro.GetProperty("field").GetString().Should().Be("email");
        primeiro.GetProperty("code").GetString().Should().Be(ValidationErrorCodes.Formato);
        primeiro.GetProperty("message").GetString().Should().Be("E-mail inválido");
    }

    /// <summary>
    /// Cada categoria de validator publica o código da taxonomia, e não o nome da classe
    /// interna do FluentValidation (<c>NotEmptyValidator</c>, <c>MaximumLengthValidator</c>…)
    /// que vazava para o contrato quando nenhuma regra declarava <c>.WithErrorCode</c>.
    /// </summary>
    [Theory]
    [InlineData(nameof(ComandoDeTeste.Nome), "", ValidationErrorCodes.Obrigatorio)]
    [InlineData(nameof(ComandoDeTeste.Nome), "nome longo demais", ValidationErrorCodes.Tamanho)]
    [InlineData(nameof(ComandoDeTeste.Email), "invalido", ValidationErrorCodes.Formato)]
    [InlineData(nameof(ComandoDeTeste.Idade), "-1", ValidationErrorCodes.Faixa)]
    [InlineData(nameof(ComandoDeTeste.Apelido), "proibido", ValidationErrorCodes.Regra)]
    public async Task InvokeAsync_ComValidationException_CodeDeCadaViolacaoVemDaTaxonomia(
        string campo, string valor, string codeEsperado)
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ => throw ExcecaoDeValidacao(ComandoCom(campo, valor)));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        JsonElement errors = doc.RootElement.GetProperty("errors");
        errors.GetArrayLength().Should().Be(1);
        errors[0].GetProperty("code").GetString().Should().Be(codeEsperado);
    }

    [Fact]
    public async Task InvokeAsync_ComWithErrorCodeExplicito_CodeVemDoMapeamentoDaRegra()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw ExcecaoDeValidacao(ComandoValido() with { Cpf = "123" }));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        doc.RootElement.GetProperty("errors")[0].GetProperty("code").GetString().Should().Be("uniplus.cpf.invalido");
    }

    [Fact]
    public async Task InvokeAsync_ComViolacaoEmColecao_FieldEmCamelCasePorSegmentoPreservandoIndice()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw ExcecaoDeValidacao(ComandoValido() with { Itens = [new ItemDeTeste(1), new ItemDeTeste(0)] }));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        JsonElement primeiro = doc.RootElement.GetProperty("errors")[0];
        primeiro.GetProperty("field").GetString().Should().Be("itens[1].quantidade");
        primeiro.GetProperty("code").GetString().Should().Be(ValidationErrorCodes.Faixa);
    }

    [Fact]
    public async Task InvokeAsync_ComValidationException_TitleVemDoMapper()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw ExcecaoDeValidacao(ComandoValido() with { Nome = "" }));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        doc.RootElement.GetProperty("title").GetString().Should().Be("Erro de validação");
        doc.RootElement.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status422UnprocessableEntity);
    }

    [Fact]
    public async Task InvokeAsync_ComValidationException_DeveConterExtensionsRfc9457()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw ExcecaoDeValidacao(ComandoValido() with { Nome = "" }));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.validacao");
        doc.RootElement.GetProperty("instance").GetString().Should().StartWith("urn:uuid:");
        ConferirTraceId(doc);
    }

    [Fact]
    public async Task InvokeAsync_ComValidationException_InstanceDeveSerUrnUuidOpaco()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw ExcecaoDeValidacao(ComandoValido() with { Cpf = "123" }));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        string? instance = doc.RootElement.GetProperty("instance").GetString();
        instance.Should().StartWith("urn:uuid:");
        Guid.TryParse(instance!["urn:uuid:".Length..], out _).Should().BeTrue();
    }

    [Fact(DisplayName = "No 422 de validação, o type de cada item é a base do catálogo seguida do code do item")]
    public async Task InvokeAsync_ComValidationException_TypeDeCadaItemEABaseMaisOCode()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ => throw new ValidationException(
        [
            new ValidationFailure("Email", "E-mail inválido") { ErrorCode = ValidationErrorCodes.Formato },
            new ValidationFailure("Nome", "Regra sem página própria") { ErrorCode = "Codigo.SemMapeamento" },
        ]));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        doc.RootElement.GetProperty("errors").EnumerateArray().Select(static item => item.GetProperty("type").GetString())
            .Should().Equal(BaseUriDoCatalogo + ValidationErrorCodes.Formato, BaseUriDoCatalogo + "uniplus.erro_nao_mapeado");
    }

    // ─── DbUpdateConcurrencyException → 409 (ADR-0119) ────────────────────

    [Fact]
    public async Task InvokeAsync_ComDbUpdateConcurrencyException_DeveRetornar409()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw new DbUpdateConcurrencyException("conflito sintético de teste"));

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status409Conflict);
    }

    [Fact]
    public async Task InvokeAsync_ComDbUpdateConcurrencyException_ContentTypeDeveSerApplicationProblemJson()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw new DbUpdateConcurrencyException("conflito sintético de teste"));

        await middleware.InvokeAsync(context);

        context.Response.ContentType.Should().Contain("application/problem+json");
    }

    [Fact]
    public async Task InvokeAsync_ComDbUpdateConcurrencyException_DeveConterExtensionsRfc9457()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw new DbUpdateConcurrencyException("conflito sintético de teste"));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.concorrencia.conflito");
        doc.RootElement.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status409Conflict);
        doc.RootElement.GetProperty("detail").GetString().Should().NotBeNullOrWhiteSpace();
        doc.RootElement.GetProperty("instance").GetString().Should().StartWith("urn:uuid:");
        ConferirTraceId(doc);
    }

    // ─── Exception genérica → 500 ─────────────────────────────────────────

    [Fact]
    public async Task InvokeAsync_ComExcecaoGenerica_DeveRetornar500()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ => throw new InvalidOperationException("erro interno"));

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public async Task InvokeAsync_ComExcecaoGenerica_ContentTypeDeveSerApplicationProblemJson()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ => throw new InvalidOperationException("qualquer erro"));

        await middleware.InvokeAsync(context);

        context.Response.ContentType.Should().Contain("application/problem+json");
    }

    [Fact]
    public async Task InvokeAsync_ComExcecaoGenerica_DetailDeveSerMensagemOpaca()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw new InvalidOperationException("dado sensível do banco de dados"));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        string? detail = doc.RootElement.GetProperty("detail").GetString();
        detail.Should().NotContain("dado sensível", "a mensagem interna não deve vazar para o cliente");
        detail.Should().Be("Ocorreu um erro inesperado. Tente novamente mais tarde.");
    }

    [Fact]
    public async Task InvokeAsync_ComExcecaoGenerica_DeveConterExtensionsRfc9457()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ => throw new InvalidOperationException("erro"));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.internal.unexpected");
        doc.RootElement.GetProperty("instance").GetString().Should().StartWith("urn:uuid:");
        ConferirTraceId(doc);
    }

    // ─── type aponta para o catálogo público ──────────────────────────────

    /// <summary>
    /// As três recusas que o próprio middleware emite não passam pelo registro de erros de
    /// domínio, então o <c>type</c> delas só se liga ao catálogo aqui. Um caminho ficar
    /// para trás é um erro cujo consumidor não encontra a explicação.
    /// </summary>
    [Theory]
    [InlineData("uniplus.validacao")]
    [InlineData("uniplus.concorrencia.conflito")]
    [InlineData("uniplus.internal.unexpected")]
    public async Task InvokeAsync_QualquerRecusaDoBoundary_TypeUsaBaseDoCatalogo(string codeEsperado)
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ => throw ExcecaoPara(codeEsperado));

        await middleware.InvokeAsync(context);

        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        doc.RootElement.GetProperty("type").GetString()
            .Should().Be(BaseUriDoCatalogo + codeEsperado);
    }

    // ─── Helpers ──────────────────────────────────────────────────────────

    private static Exception ExcecaoPara(string code) => code switch
    {
        "uniplus.validacao" => ExcecaoDeValidacao(ComandoValido() with { Nome = "" }),
        "uniplus.concorrencia.conflito" => new DbUpdateConcurrencyException("conflito"),
        _ => new InvalidOperationException("erro"),
    };

    private static ComandoDeTeste ComandoValido() =>
        new("Nome", "pessoa@exemplo.com", 30, "apelido", "52998224725", [new ItemDeTeste(1)]);

    private static ComandoDeTeste ComandoCom(string campo, string valor) => campo switch
    {
        nameof(ComandoDeTeste.Nome) => ComandoValido() with { Nome = valor },
        nameof(ComandoDeTeste.Email) => ComandoValido() with { Email = valor },
        nameof(ComandoDeTeste.Idade) => ComandoValido() with { Idade = int.Parse(valor, System.Globalization.CultureInfo.InvariantCulture) },
        _ => ComandoValido() with { Apelido = valor },
    };

    private static void ConferirTraceId(JsonDocument corpo) =>
        corpo.RootElement.GetProperty("traceId").GetString()
            .Should().MatchRegex("^[0-9a-f]{32}$", "traceId deve ser 32 hex lowercase (W3C)");

    // Exceção montada pelo validator real, como o pipeline do Wolverine faz: o ErrorCode de
    // cada falha é o que o resolver global produz, e não um valor escrito à mão no teste.
    private static ValidationException ExcecaoDeValidacao(ComandoDeTeste comando)
    {
        ValidationErrorCodes.InstallGlobalResolver();
        ValidationResult resultado = new ComandoDeTesteValidator().Validate(comando);
        resultado.IsValid.Should().BeFalse("o cenário precisa de ao menos uma violação");
        return new ValidationException(resultado.Errors);
    }

    [Fact(DisplayName = "Falha ao gravar o registro de acesso responde 503 com o código do catálogo, sem vazar a causa")]
    public async Task InvokeAsync_RegistroDeAcessoNaoGravado_Responde503()
    {
        DefaultHttpContext context = MiddlewareDeErrosDeTeste.CriarContexto();
        GlobalExceptionMiddleware middleware = MiddlewareDeErrosDeTeste.Criar(_ =>
            throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("detalhe interno do banco")));

        await middleware.InvokeAsync(context);

        context.Response.StatusCode.Should().Be(StatusCodes.Status503ServiceUnavailable);
        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(context);
        doc.RootElement.GetProperty("code").GetString().Should().Be("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar");
        doc.RootElement.GetRawText().Should().NotContain("detalhe interno do banco");
    }

    public sealed record ItemDeTeste(int Quantidade);

    public sealed record ComandoDeTeste(
        string Nome,
        string Email,
        int Idade,
        string Apelido,
        string Cpf,
        IReadOnlyList<ItemDeTeste> Itens);

    private sealed class ComandoDeTesteValidator : AbstractValidator<ComandoDeTeste>
    {
        public ComandoDeTesteValidator()
        {
            RuleFor(c => c.Nome).Cascade(CascadeMode.Stop).NotEmpty().MaximumLength(10);
            RuleFor(c => c.Email).EmailAddress().WithMessage("E-mail inválido");
            RuleFor(c => c.Idade).GreaterThanOrEqualTo(0);
            RuleFor(c => c.Apelido).Must(a => a != "proibido");
            RuleFor(c => c.Cpf).Length(11).WithErrorCode("Cpf.Invalido");
            RuleForEach(c => c.Itens).ChildRules(item => item.RuleFor(i => i.Quantidade).GreaterThan(0));
        }
    }
}
