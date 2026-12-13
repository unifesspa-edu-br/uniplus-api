namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>Cada item declarado vira a linha da banca, na ordem; a forma e as modalidades são recusadas juntas, e a chave mantém a mesma linha.</summary>
public sealed class ItensDeConferenciaDaBancaTests
{
    private static readonly Dictionary<string, ModalidadeDaConvocacaoCopiada> Cadastro = new[] { "AC", "AC_PCD" }
        .ToDictionary(static codigo => codigo, static codigo => ModalidadeDaConvocacaoCopiada.Criar(codigo, Guid.CreateVersion7()));

    private static Result<IReadOnlyList<ItemDeConferencia>> Resolver(params ItemDeConferenciaDeclarado[] itens) =>
        ItensDeConferenciaDaBanca.Resolver(itens, codigo => Cadastro.GetValueOrDefault(codigo), "etapas[0].bancas[1]", "Banca 1");

    private static ItemDeConferenciaDeclarado Item(string? chave, string? texto = "Verificar.", IReadOnlyList<string>? modalidades = null) => new(chave, texto, modalidades);

    private static BancaDaEtapa Banca() => BancaDaEtapa.Criar(
        ChaveLocal.Criar("banca").Value,
        TiposDeBancaCopiadosDeTeste.Com(TipoDeBanca.Heteroidentificacao, PapelDaBanca.AvaliaOMerito, exigeDuasOuMaisBancas: false),
        BancasDeTeste.Regra());

    [Fact(DisplayName = "Itens válidos viram linhas na ordem declarada, com posição a partir de 1")]
    public void Validos_NaOrdemDeclarada() =>
        Resolver(Item("segundo"), Item("primeiro")).Value!.Select(static item => (item.Chave.Valor, item.Posicao)).Should().Equal(("segundo", 1), ("primeiro", 2));

    [Fact(DisplayName = "Sem itens, a lista é vazia e válida")]
    public void SemItens_Vazia() => Resolver().Value.Should().BeEmpty();

    [Fact(DisplayName = "No item, omitir as modalidades não declara o filtro e a lista vazia declara nenhuma")]
    public void AusenteEVazia_SaoDiferentes()
    {
        IReadOnlyList<ItemDeConferencia> itens = Resolver(Item("a"), Item("b", modalidades: []), Item("c", modalidades: ["AC"])).Value!;

        itens.Select(static item => item.FiltroDeModalidadesDeclarado).Should().Equal(false, true, true);
        itens.Select(static item => item.ModalidadesDaConvocacao.Count).Should().Equal(0, 0, 1);
    }

    [Fact(DisplayName = "O texto de 500 caracteres é aceito e o de 501 é recusado como acima do limite")]
    public void Texto_NoLimiteEAcima()
    {
        Resolver(Item("a", new string('x', 500))).IsSuccess.Should().BeTrue();

        FieldError erro = Resolver(Item("a", new string('x', 501))).Errors.Should().ContainSingle().Subject;

        erro.Field.Should().Be("etapas[0].bancas[1].itensDeConferencia[0].texto");
        erro.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.AcimaDoLimite);
    }

    [Theory(DisplayName = "Texto ausente ou em branco é recusado como valor inválido")]
    [InlineData(null)]
    [InlineData("  ")]
    public void TextoVazio_Recusa(string? texto) =>
        Resolver(Item("a", texto)).Errors.Should().ContainSingle().Which.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.ValorInvalido);

    [Fact(DisplayName = "Chave inválida e chave repetida são recusadas na posição do item, a repetida a partir da segunda ocorrência")]
    public void Chave_InvalidaERepetida()
    {
        IReadOnlyList<FieldError> erros = Resolver(Item("A-b"), Item(null), Item("a"), Item("a")).Errors;

        erros.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].bancas[1].itensDeConferencia[0].chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ("etapas[0].bancas[1].itensDeConferencia[1].chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ("etapas[0].bancas[1].itensDeConferencia[3].chave", DocumentoDaConfiguracaoErrorCodes.ChaveRepetida));
    }

    [Fact(DisplayName = "A mesma chave em bancas diferentes não conflita, porque a conferência é por lista")]
    public void MesmaChaveEmOutraLista_Valida()
    {
        Resolver(Item("a")).IsSuccess.Should().BeTrue();
        Resolver(Item("a")).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "Modalidade desconhecida e repetida no item acumulam com a forma, a forma primeiro, com o campo do item")]
    public void Modalidades_AcumulamComAForma()
    {
        IReadOnlyList<FieldError> erros = Resolver(Item("a", modalidades: ["XX"]), Item("A", modalidades: ["AC", "AC"])).Errors;

        erros.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("etapas[0].bancas[1].itensDeConferencia[1].chave", DocumentoDaConfiguracaoErrorCodes.ValorInvalido),
            ("etapas[0].bancas[1].itensDeConferencia[0].modalidadesDaConvocacao[0]", BancaErrorCodes.ModalidadeDaConvocacaoDesconhecida),
            ("etapas[0].bancas[1].itensDeConferencia[1].modalidadesDaConvocacao[1]", BancaErrorCodes.ModalidadeDaConvocacaoRepetida));
    }

    [Fact(DisplayName = "Declarar de novo mantém a linha de mesma chave, muda o texto e a posição, retira a ausente e inclui a nova")]
    public void Redeclarar_MantemALinhaDaChave()
    {
        BancaDaEtapa banca = Banca();
        banca.DeclararItensDeConferencia(Resolver(Item("a", "Texto antigo."), Item("b"), Item("c")).Value!);
        ItemDeConferencia linhaDeC = banca.ItensDeConferencia.Single(static item => item.Chave.Valor == "c");

        banca.DeclararItensDeConferencia(Resolver(Item("c", "Texto novo.", ["AC"]), Item("d"), Item("a", "Texto antigo.")).Value!);

        banca.ItensDeConferencia.Select(static item => (item.Chave.Valor, item.Posicao)).Should().BeEquivalentTo([("c", 1), ("d", 2), ("a", 3)]);
        ItemDeConferencia atual = banca.ItensDeConferencia.Single(static item => item.Chave.Valor == "c");
        atual.Should().BeSameAs(linhaDeC);
        atual.Texto.Should().Be("Texto novo.");
        atual.FiltroDeModalidadesDeclarado.Should().BeTrue();
    }

    [Fact(DisplayName = "Ao congelar, a origem de cada modalidade do item é recopiada do cadastro vivo; a de código que o cadastro perdeu fica como está")]
    public void Recopia_AtualizaAOrigemEPreservaAModalidadeDesativada()
    {
        BancaDaEtapa banca = Banca();
        banca.DeclararItensDeConferencia(Resolver(Item("a", modalidades: ["AC", "AC_PCD"])).Value!);
        Guid origemDoAcPcd = banca.ItensDeConferencia.Single().ModalidadesDaConvocacao.Single(static m => m.Codigo == "AC_PCD").OrigemId;
        ModalidadeDaConvocacaoCopiada acRenomeada = ModalidadeDaConvocacaoCopiada.Criar("AC", Guid.CreateVersion7());

        banca.RecopiarModalidades(new Dictionary<string, ModalidadeDaConvocacaoCopiada> { ["AC"] = acRenomeada });

        IReadOnlyCollection<ModalidadeDaConvocacaoCopiada> modalidades = banca.ItensDeConferencia.Single().ModalidadesDaConvocacao;
        modalidades.Single(static m => m.Codigo == "AC").OrigemId.Should().Be(acRenomeada.OrigemId);
        modalidades.Single(static m => m.Codigo == "AC_PCD").OrigemId.Should().Be(origemDoAcPcd);
    }

    [Fact(DisplayName = "Assumir a declaração da banca leva os itens dela, e a banca devolvida sem itens os retira")]
    public void AssumirDeclaracao_LevaOsItens()
    {
        BancaDaEtapa viva = Banca();
        viva.DeclararItensDeConferencia(Resolver(Item("a")).Value!);
        BancaDaEtapa declarada = Banca();
        declarada.DeclararItensDeConferencia(Resolver(Item("b"), Item("a", "Novo.")).Value!);

        ((IBancaDoLugar<BancaDaEtapa>)viva).AssumirDeclaracao(declarada);
        viva.ItensDeConferencia.Select(static item => item.Chave.Valor).Should().Equal("b", "a");

        ((IBancaDoLugar<BancaDaEtapa>)viva).AssumirDeclaracao(Banca());
        viva.ItensDeConferencia.Should().BeEmpty();
    }

    [Fact(DisplayName = "O item recusa construção com texto longo, posição zero ou texto vazio")]
    public void Criar_RecusaInvalidos()
    {
        FluentActions.Invoking(() => ItemDeConferencia.Criar(ChaveLocal.Criar("a").Value, new string('x', 501), 1)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ItemDeConferencia.Criar(ChaveLocal.Criar("a").Value, "ok", 0)).Should().Throw<ArgumentException>();
        FluentActions.Invoking(() => ItemDeConferencia.Criar(ChaveLocal.Criar("a").Value, " ", 1)).Should().Throw<ArgumentException>();
    }
}
