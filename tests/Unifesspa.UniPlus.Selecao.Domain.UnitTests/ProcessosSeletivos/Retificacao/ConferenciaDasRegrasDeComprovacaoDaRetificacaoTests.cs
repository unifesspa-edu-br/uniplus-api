namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Retificacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FaseDaRetificacaoDeTeste;

public sealed class ConferenciaDasRegrasDeComprovacaoDaRetificacaoTests
{
    private const string Lista = "/documentosExigidos/regrasDeComprovacao";
    private const string Exigencias = "/documentosExigidos/exigencias";

    private static RegraDeComprovacaoNoDocumento Documento(int posicao, string chave) => new(posicao, FormaDeComprovacao.Documento, chave) { QuantidadeMinima = 1 };
    private static RegraDeComprovacaoNoDocumento Grupo(int posicao, params RegraDeComprovacaoNoDocumento[] itens) => new(posicao, FormaDeComprovacao.TodosOsItens, null) { Itens = itens };
    private static AlteracoesDoDocumento.Alteracao Alteracao(string chave, TipoDaAlteracao tipo) => new(Exigencias, chave, null, Exigencias, tipo);
    private static IReadOnlyList<FieldError> Conferir(RegraDeComprovacaoNoDocumento[] anterior, RegraDeComprovacaoNoDocumento[] enviado,
        AlteracoesDoDocumento.Alteracao[] alteracoes, params string[] recusadas) =>
        ConferenciaDasRegrasDeComprovacaoDaRetificacao.Conferir(anterior, enviado, new(alteracoes), recusadas.ToHashSet(StringComparer.Ordinal),
            new ExigenciasDeclaradas([], []), new AndamentoDasFases([], [], Dados(Iniciadas())));

    [Fact]
    public void Conferir_InclusaoNoNivelSuperior_Aceita() =>
        Conferir([Documento(0, "a")], [Documento(0, "a"), Documento(1, "b")], [Alteracao("b", TipoDaAlteracao.ParteIncluida)]).Should().BeEmpty();

    [Fact]
    public void Conferir_InclusaoEmGrupoNovo_Aceita() =>
        Conferir([Documento(0, "a")], [Documento(0, "a"), Grupo(1, Documento(0, "b"))], [Alteracao("b", TipoDaAlteracao.ParteIncluida)]).Should().BeEmpty();

    [Fact]
    public void Conferir_InclusaoEmGrupoExistente_RecusaNoItem() =>
        Conferir([Grupo(0, Documento(0, "a"))], [Grupo(0, Documento(0, "a"), Documento(1, "b"))], [Alteracao("b", TipoDaAlteracao.ParteIncluida)])
            .Should().ContainSingle().Which.Field.Should().Be(Lista + "/0/itens/1");

    [Fact]
    public void Conferir_InclusaoDeGrupoEmGrupoExistente_RecusaNoGrupo() =>
        Conferir([Grupo(0, Documento(0, "a"))], [Grupo(0, Documento(0, "a"), Grupo(1, Documento(0, "b")))], [Alteracao("b", TipoDaAlteracao.ParteIncluida)])
            .Should().ContainSingle().Which.Field.Should().Be(Lista + "/0/itens/1");

    [Fact]
    public void Conferir_RetiradaDeItemEAjusteDePosicao_Aceita() =>
        Conferir([Grupo(0, Documento(0, "a"), Documento(1, "b"))], [Grupo(0, Documento(0, "b"))], [Alteracao("a", TipoDaAlteracao.ParteRetirada)]).Should().BeEmpty();

    [Fact]
    public void Conferir_RetiradaQueEsvaziaGrupo_Aceita() =>
        Conferir([Grupo(0, Documento(0, "a")), Documento(1, "b")], [Documento(0, "b")], [Alteracao("a", TipoDaAlteracao.ParteRetirada)]).Should().BeEmpty();

    [Fact]
    public void Conferir_InclusaoRecusadaNaLeitura_IgnoraItem() =>
        Conferir([Grupo(0, Documento(0, "a"))], [Grupo(0, Documento(0, "a"), Documento(1, "b"))], [Alteracao("b", TipoDaAlteracao.ParteIncluida)], "b").Should().BeEmpty();

    [Fact]
    public void Conferir_MudancaDeCampoMantido_RecusaNoPrimeiroItem() =>
        Conferir([Grupo(0, Documento(0, "a"))], [Grupo(0, Documento(0, "a") with { QuantidadeMinima = 2 })], [])
            .Should().ContainSingle().Which.Field.Should().Be(Lista + "/0/itens/0");

    [Fact]
    public void Conferir_ReordenacaoDasMantidas_RecusaNoPrimeiroItem() =>
        Conferir([Documento(0, "a"), Documento(1, "b")], [Documento(0, "b"), Documento(1, "a")], [])
            .Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.AlteracaoAindaNaoAceita);
    private static DocumentoExigido Exigencia(string chave, FaseCronograma fase) => DocumentoExigido.Criar(ChaveLocal.Criar(chave).Value,
        new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOC", "Documento", "GERAL", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(fase.Id, null, FormularioDeTeste.FormularioDaInscricao),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []), new IndeferimentoDoDocumento(false, null, []),
            new RequisitosDoDocumento(FormatosPermitidos.Criar(true, null).Value!, null, null, null), null)).Value!;

    [Fact]
    public void Conferir_RetiradaDeGrupoComFaseConcluida_Recusa()
    {
        FaseCronograma concluida = Fase(1, "PROVA", (Instante.AddDays(-3), Instante.AddDays(-1)));
        FaseCronograma aberta = Fase(2, "INSCRICAO", (Instante.AddDays(-1), Instante.AddDays(2)));
        ExigenciasDeclaradas exigencias = new([Exigencia("a", aberta), Exigencia("b", concluida)], []);
        AndamentoDasFases andamento = new([aberta, concluida], [], Dados(Iniciadas(aberta, concluida)));
        IReadOnlyList<FieldError> recusas = ConferenciaDasRegrasDeComprovacaoDaRetificacao.Conferir(
            [Grupo(0, Documento(0, "a"), Documento(1, "b"))], [Grupo(0, Documento(0, "b"))],
            new([Alteracao("a", TipoDaAlteracao.ParteRetirada)]), new HashSet<string>(StringComparer.Ordinal), exigencias, andamento);
        recusas.Should().ContainSingle().Which.Error.Code.Should().Be(RetificacaoErrorCodes.FaseConcluidaAlterada);
    }

    [Fact]
    public void Conferir_QuantidadePadraoOmitida_Aceita() =>
        Conferir([Documento(0, "a")], [Documento(0, "a") with { QuantidadeMinima = null }], []).Should().BeEmpty();

    [Fact]
    public void Conferir_OcorrenciasEBasesLegaisEmOutraOrdemComInclusaoPermitida_Aceita()
    {
        RegraDeComprovacaoNoDocumento publicada = ComOcorrenciasEBases(["B", "A", "B"], "Lei", "Portaria", "Lei");
        RegraDeComprovacaoNoDocumento enviada = ComOcorrenciasEBases(["A", "B", "B"], "Portaria", "Lei", "Lei");

        Conferir([publicada, Grupo(1, publicada)], [enviada, Grupo(1, enviada), Documento(2, "b")], [Alteracao("b", TipoDaAlteracao.ParteIncluida)]).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_OcorrenciaOuBaseLegalRepetidaOutroNumeroDeVezes_RecusaARegra()
    {
        RegraDeComprovacaoNoDocumento publicada = ComOcorrenciasEBases(["A", "A", "B"], "Lei", "Lei", "Portaria");
        RegraDeComprovacaoNoDocumento[] alteradas =
        [
            publicada with { OcorrenciasEsperadas = ["A", "B", "B"] }, publicada with { OcorrenciasEsperadas = ["A", "B"] },
            publicada with { BasesLegais = Bases("Lei", "Portaria", "Portaria") }, publicada with { BasesLegais = Bases("Lei", "Portaria") },
        ];

        foreach (RegraDeComprovacaoNoDocumento alterada in alteradas)
            Conferir([publicada], [alterada], []).Should().ContainSingle().Which.Field.Should().Be(Lista + "/0");
    }

    private static RegraDeComprovacaoNoDocumento ComOcorrenciasEBases(string[] ocorrencias, params string[] normas) =>
        Documento(0, "a") with { OcorrenciasEsperadas = ocorrencias, BasesLegais = Bases(normas) };

    private static BaseLegalNoDocumento[] Bases(params string[] normas) =>
        [.. normas.Select(static (norma, posicao) => new BaseLegalNoDocumento(posicao, norma, null, null, null))];

    [Fact]
    public void Conferir_AlteracoesNosAtributosDaRegra_RecusaCadaUma()
    {
        RegraDeComprovacaoNoDocumento original = Documento(0, "a");
        RegraDeComprovacaoNoDocumento[] alteradas = [original with { Forma = FormaDeComprovacao.TodosOsItens },
            original with { GrupoDoFormularioParaRepeticao = "grupo" },
            original with { CriterioDeDistincao = CriterioDeDistincaoDasApresentacoes.Ocorrencia }, original with { DataReferencia = new DateOnly(2027, 1, 1) },
            original with { OcorrenciasEsperadas = ["primeira"] }, original with { BasesLegais = [new(0, "norma", null, null, null)] }];
        foreach (RegraDeComprovacaoNoDocumento alterada in alteradas)
            Conferir([original], [alterada], []).Should().ContainSingle().Which.Field.Should().Be(Lista + "/0");
    }

    [Fact]
    public void Conferir_RetiradaDeGrupoComFasesAbertas_Aceita()
    {
        FaseCronograma primeira = Fase(1, "PROVA", (Instante.AddDays(-1), Instante.AddDays(1)));
        FaseCronograma segunda = Fase(2, "INSCRICAO", (Instante.AddDays(-1), Instante.AddDays(2)));
        ExigenciasDeclaradas exigencias = new([Exigencia("a", primeira), Exigencia("b", segunda)], []);
        AndamentoDasFases andamento = new([primeira, segunda], [], Dados(Iniciadas(primeira, segunda)));
        IReadOnlyList<FieldError> recusas = ConferenciaDasRegrasDeComprovacaoDaRetificacao.Conferir(
            [Grupo(0, Documento(0, "a"), Documento(1, "b"))], [Grupo(0, Documento(0, "b"))],
            new([Alteracao("a", TipoDaAlteracao.ParteRetirada)]), new HashSet<string>(StringComparer.Ordinal), exigencias, andamento);
        recusas.Should().BeEmpty();
    }

    [Fact]
    public void Conferir_ItemNaoCorrespondenteNoFinal_RecusaNoItem() =>
        Conferir([Documento(0, "a")], [Documento(0, "a"), Documento(1, "b")], [])
            .Should().ContainSingle().Which.Field.Should().Be(Lista + "/1");

    [Fact]
    public void Conferir_GrupoComFaseConcluidaDeslocado_ApontaPosicaoEnviada()
    {
        FaseCronograma concluida = Fase(1, "PROVA", (Instante.AddDays(-3), Instante.AddDays(-1)));
        FaseCronograma aberta = Fase(2, "INSCRICAO", (Instante.AddDays(-1), Instante.AddDays(2)));
        ExigenciasDeclaradas exigencias = new([Exigencia("a", aberta), Exigencia("b", concluida)], []);
        AndamentoDasFases andamento = new([aberta, concluida], [], Dados(Iniciadas(aberta, concluida)));
        IReadOnlyList<FieldError> recusas = ConferenciaDasRegrasDeComprovacaoDaRetificacao.Conferir(
            [Grupo(0, Documento(0, "a"), Documento(1, "b"))], [Documento(0, "c"), Grupo(1, Documento(0, "b"))],
            new([Alteracao("a", TipoDaAlteracao.ParteRetirada), Alteracao("c", TipoDaAlteracao.ParteIncluida)]),
            new HashSet<string>(StringComparer.Ordinal), exigencias, andamento);
        recusas.Should().ContainSingle().Which.Field.Should().Be(Lista + "/1");
    }

}
