namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Validators;

using AwesomeAssertions;

using FluentValidation.Results;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Validators.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DefinirEtapasCommandValidatorTests
{
    private static readonly Guid TipoEtapaOrigemIdValido = Guid.CreateVersion7();

    private static EtapaProcessoInput EtapaValida() =>
        new("Prova Objetiva", CaraterEtapa.Classificatoria.Codigo(), TipoEtapaOrigemIdValido, 1, CondicaoDoPublico: null, 3m, null,
            Produtos: [], Bancas: [], Recursos: []);

    [Fact(DisplayName = "Validator passa com ao menos uma etapa válida")]
    public void Aceita_ComandoValido()
    {
        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [EtapaValida()]));

        result.IsValid.Should().BeTrue();
    }

    /// <summary>
    /// <para>
    /// A gravação substitui a coleção inteira, então um nulo que chegasse ao handler apagaria
    /// em silêncio o que a etapa declara. Esta regra o transforma em recusa nomeada, em vez de
    /// deixá-lo virar lista vazia.
    /// </para>
    /// <para>
    /// A carga com <c>"produtos": null</c> chega mesmo até aqui vindo do HTTP — o tipo
    /// não-anulável não a barra no binding. Quem prova o caminho inteiro, e que a resposta é
    /// 422 nomeando o campo, é o teste de integração do <c>PUT /etapas</c> com as três
    /// coleções nulas; este isola a regra.
    /// </para>
    /// </summary>
    [Theory(DisplayName = "Validator recusa coleção nula na etapa — o nulo não vira lista vazia")]
    [InlineData("produtos", "Etapas[0].Produtos")]
    [InlineData("bancas", "Etapas[0].Bancas")]
    [InlineData("recursos", "Etapas[0].Recursos")]
    public void Rejeita_ColecaoNula(string colecao, string propriedadeEsperada)
    {
        EtapaProcessoInput etapa = colecao switch
        {
            "produtos" => EtapaValida() with { Produtos = null! },
            "bancas" => EtapaValida() with { Bancas = null! },
            _ => EtapaValida() with { Recursos = null! },
        };

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == propriedadeEsperada);
    }

    [Fact(DisplayName = "Validator acumula as recusas das três coleções ausentes, na ordem produtos, bancas e recursos")]
    public void Rejeita_TresColecoesNulas_AcumulaNaOrdem()
    {
        EtapaProcessoInput etapa = EtapaValida() with { Produtos = null!, Bancas = null!, Recursos = null! };

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.Errors.Select(static e => e.PropertyName).Should().Equal("Etapas[0].Produtos", "Etapas[0].Bancas", "Etapas[0].Recursos");
    }

    /// <summary>
    /// A lista vazia é a declaração explícita de que a etapa não tem nenhum — o contraponto
    /// da recusa acima, e o que impede que exigir a chave vire exigir conteúdo.
    /// </summary>
    [Fact(DisplayName = "Validator aceita as três coleções vazias — vazio é declaração, não omissão")]
    public void Aceita_ColecoesVazias()
    {
        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [EtapaValida()]));

        result.IsValid.Should().BeTrue();
    }

    /// <summary>
    /// Item nulo dentro das coleções aninhadas passa incólume pelo `ChildRules`, e o handler o
    /// desreferencia — o papel do produto, o tipo da banca, a âncora do recurso. É a mesma
    /// proteção que o array de etapas já tinha, um nível abaixo.
    /// </summary>
    [Theory(DisplayName = "Validator recusa item nulo nas coleções da etapa")]
    [InlineData("produtos")]
    [InlineData("bancas")]
    [InlineData("recursos")]
    public void Rejeita_ItemNuloNasColecoesAninhadas(string colecao)
    {
        EtapaProcessoInput etapa = colecao switch
        {
            "produtos" => EtapaValida() with { Produtos = [null!] },
            "bancas" => EtapaValida() with { Bancas = [null!] },
            _ => EtapaValida() with { Recursos = [null!] },
        };

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("não pode ser nulo", StringComparison.Ordinal));
    }

    /// <summary>
    /// A guarda de argumento de <c>ProdutoDaEtapa.Criar</c> LANÇA com código vazio. Sem a
    /// regra de forma aqui, o corpo malformado chegaria lá e viraria falha de servidor, em vez
    /// da recusa de validação que nomeia o campo — como já acontece nos produtos da fase.
    /// </summary>
    [Fact(DisplayName = "Validator recusa produto da etapa sem código de ato")]
    public void Rejeita_ProdutoSemAtoCodigo()
    {
        EtapaProcessoInput etapa = EtapaValida() with
        {
            Produtos = [new ProdutoDaEtapaInput(string.Empty, "PRELIMINAR")],
        };

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.ErrorMessage.Contains("código do ato", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "Validator aceita produto da etapa com código declarado")]
    public void Aceita_ProdutoComAtoCodigo()
    {
        EtapaProcessoInput etapa = EtapaValida() with
        {
            Produtos = [new ProdutoDaEtapaInput("RESULTADO_CLASSIFICACAO", "PRELIMINAR")],
        };

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.IsValid.Should().BeTrue();
    }

    [Fact(DisplayName = "Validator aceita lista de etapas vazia (processo sem prova é válido)")]
    public void Aceita_ListaVazia()
    {
        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), []));

        result.IsValid.Should().BeTrue();
    }

    [Fact(DisplayName = "Validator falha quando a lista de etapas é nula")]
    public void Rejeita_ListaNula()
    {
        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), null!));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Etapas");
    }

    [Fact(DisplayName = "Validator passa com caráter Nenhum — a rejeição é do agregado (EtapaProcesso.Criar, ADR-0125)")]
    public void Aceita_CaraterNenhumNoValidator()
    {
        EtapaProcessoInput etapa = new("Prova Objetiva", null, TipoEtapaOrigemIdValido, 1, CondicaoDoPublico: null, 3m, null,
            Produtos: [], Bancas: [], Recursos: []);

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.IsValid.Should().BeTrue();
    }

    /// <summary>
    /// Tipo é obrigatório desde a definição da etapa. Sem produção em
    /// nenhum ambiente, não há transição com tipo opcional (ver ADR-0123).
    /// </summary>
    [Fact(DisplayName = "Validator falha quando TipoEtapaOrigemId não é informado")]
    public void Rejeita_TipoEtapaOrigemIdVazio()
    {
        EtapaProcessoInput etapa = new("Prova Objetiva", CaraterEtapa.Classificatoria.Codigo(), Guid.Empty, 1, CondicaoDoPublico: null, 3m, null,
            Produtos: [], Bancas: [], Recursos: []);

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(e => e.PropertyName == "Etapas[0].TipoEtapaOrigemId");
    }

    [Fact(DisplayName = "Validator passa com peso não positivo — a rejeição é do agregado (EtapaProcesso.Criar, ADR-0125)")]
    public void Aceita_PesoNaoPositivoNoValidator()
    {
        EtapaProcessoInput etapa = new("Prova Objetiva", CaraterEtapa.Classificatoria.Codigo(), TipoEtapaOrigemIdValido, 1, CondicaoDoPublico: null, 0m, null,
            Produtos: [], Bancas: [], Recursos: []);

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.IsValid.Should().BeTrue();
    }

    [Fact(DisplayName = "Validator falha (sem estourar) quando o array de etapas tem item nulo")]
    public void Rejeita_ItemNulo()
    {
        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [null!]));

        result.IsValid.Should().BeFalse();
    }

    [Fact(DisplayName = "Validator recusa item e nível nulos nas listas, em vez de deixar o handler estourar")]
    public void Rejeita_ItemENivelNulos()
    {
        EtapaProcessoInput etapa = EtapaValida() with { ItensDeAvaliacao = [null!], EscalaDeAtendimento = [null!] };

        ValidationResult result = new DefinirEtapasCommandValidator()
            .Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        result.Errors.Select(static e => e.PropertyName).Should().BeEquivalentTo(
            "Etapas[0].ItensDeAvaliacao[0]", "Etapas[0].EscalaDeAtendimento[0]");
    }

    [Theory(DisplayName = "Validator recusa o código do ato do produto da etapa ausente, nulo, vazio ou em branco, apontando o campo")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejeita_CodigoDoAtoDoProdutoAusente(string? atoCodigo)
    {
        EtapaProcessoInput etapa = EtapaValida() with { Produtos = [new ProdutoDaEtapaInput(atoCodigo, null)] };

        ValidationResult resultado = new DefinirEtapasCommandValidator().Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        resultado.Errors.Select(static e => e.PropertyName).Should().Equal("Etapas[0].Produtos[0].AtoCodigo");
    }

    [Fact(DisplayName = "Validator recusa o código do ato ausente de dois produtos na mesma resposta")]
    public void Rejeita_CodigoDoAtoAusenteEmDoisProdutos_Acumula()
    {
        EtapaProcessoInput etapa = EtapaValida() with
        {
            Produtos = [new ProdutoDaEtapaInput(null, null), new ProdutoDaEtapaInput("RESULTADO", null), new ProdutoDaEtapaInput(null, null)],
        };

        ValidationResult resultado = new DefinirEtapasCommandValidator().Validate(new DefinirEtapasCommand(Guid.CreateVersion7(), [etapa]));

        resultado.Errors.Select(static e => e.PropertyName).Should().Equal("Etapas[0].Produtos[0].AtoCodigo", "Etapas[0].Produtos[2].AtoCodigo");
    }
}
