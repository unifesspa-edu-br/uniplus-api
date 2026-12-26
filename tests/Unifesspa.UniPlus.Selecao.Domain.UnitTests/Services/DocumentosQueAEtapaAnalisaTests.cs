namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>Os documentos que a etapa analisa: só os das exigências informadas que se aplicam, com a dispensa dada pelo grupo inteiro.</summary>
public sealed class DocumentosQueAEtapaAnalisaTests
{
    private const string Deficiencia = "TIPO_DEFICIENCIA";
    private const string Escola = "TIPO_ESCOLA";

    private static readonly Guid Etapa = Guid.CreateVersion7();
    private static readonly Guid OutraEtapa = Guid.CreateVersion7();
    private static readonly DefinicaoFormulario SemPerguntas = new([], [], []);

    [Fact(DisplayName = "Aparecem os documentos exigidos da pessoa e, como indefinido, o que ainda não se sabe se ela tem de apresentar")]
    public void Documentos_OsExigidosEOsIndefinidos()
    {
        RegraDeComprovacao aplicavel = Exigir(Etapa, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"));
        RegraDeComprovacao naoExigida = Exigir(Etapa, ClassificacaoDeProtecao.Pessoal, (Escola, "PRIVADA"));
        RegraDeComprovacao semResposta = Exigir(Etapa, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA"));
        RegraDeComprovacao deOutraEtapa = Exigir(OutraEtapa, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"));

        DocumentosDaEtapa apurados = DaEtapa(aplicavel, naoExigida, semResposta, deOutraEtapa)
            .ApurarComDocumentos(Respondido((Escola, "PUBLICA")), Nada, new HashSet<Guid>()).Value!;

        apurados.Documentos.Select(documento => (documento.Documento, apurados.Indefinida(documento)))
            .Should().Equal((aplicavel.DocumentoExigido!, false), (semResposta.DocumentoExigido!, true));
        apurados.Dados.DoCandidato.Should().BeEquivalentTo([Escola]);
    }

    [Theory(DisplayName = "O documento de outra etapa dispensa o da etapa quando o grupo se cumpre com um deles, e não aparece")]
    [InlineData(true)]
    [InlineData(false)]
    public void Grupo_ComDocumentoDeOutraEtapa_DecideADispensa(bool outroEntregue)
    {
        RegraDeComprovacao daEtapa = Exigir(Etapa, ClassificacaoDeProtecao.Pessoal);
        RegraDeComprovacao daOutra = Exigir(OutraEtapa, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA"));

        DocumentosDaEtapa apurados = DaEtapa(UmDos(daEtapa, daOutra))
            .ApurarComDocumentos(Respondido((Deficiencia, "FISICA")), outroEntregue ? Entregue(daOutra) : Nada, new HashSet<Guid>()).Value!;

        DocumentoAvaliado unico = apurados.Documentos.Should().ContainSingle().Subject;
        unico.Documento.Should().BeSameAs(daEtapa.DocumentoExigido);
        unico.DispensadoPeloGrupo.Should().Be(outroEntregue);
        apurados.Dados.DoCandidato.Should().BeEmpty();
    }

    [Fact(DisplayName = "A avaliação dos documentos cita o que decide a dispensa, inclusive o de outra etapa no mesmo grupo")]
    public void Citacoes_DosDocumentos_IncluemAsDoGrupoQueDispensa()
    {
        DadosQueAEtapaAnalisa daEtapa = DaEtapa(
            UmDos(Exigir(Etapa, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA")), Exigir(OutraEtapa, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA"))));

        daEtapa.CitacoesDosDocumentos(SemPerguntas).DoCandidato.Should().BeEquivalentTo([Escola, Deficiencia]);
        daEtapa.ClassesDosDados().Should().BeEquivalentTo([ClassificacaoDeProtecao.Pessoal, ClassificacaoDeProtecao.Sensivel]);
        daEtapa.ClassesDosDocumentos().Should().Equal(ClassificacaoDeProtecao.Pessoal);
    }

    [Fact(DisplayName = "O dado sem classe na versão conta como sensível, e a modalidade da convocação não é dado da pessoa")]
    public void ClassesDosDados_SemClasse_ContaComoSensivel()
    {
        DaEtapa(Exigir(Etapa, ClassificacaoDeProtecao.Pessoal, ("DADO_SEM_CLASSE", "SIM"))).ClassesDosDados()
            .Should().Equal(ClassificacaoDeProtecao.Sensivel);
        DaEtapa(Exigir(Etapa, ClassificacaoDeProtecao.Pessoal, (BancasDaChamadaDeTeste.ModalidadeDaConvocacao, "LB_PPI"))).ClassesDosDados()
            .Should().BeEmpty();
    }

    [Fact(DisplayName = "O grupo que exige todos os documentos não dispensa nenhum, e o que a outra etapa cita não é lido")]
    public void Citacoes_GrupoQueExigeTodos_NaoCitamODeOutraEtapa()
    {
        RegraDeComprovacao todos = Grupo(FormaDeComprovacao.TodosOsItens, null,
            Exigir(Etapa, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA")), Exigir(OutraEtapa, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA")));

        DaEtapa(todos).CitacoesDosDocumentos(SemPerguntas).DoCandidato.Should().BeEquivalentTo([Escola]);
    }

    [Fact(DisplayName = "A exigência indefinida não abre o dado que ela cita, ainda que outro dado dela esteja respondido")]
    public void ExigenciaIndefinida_NaoAbreDado()
    {
        RegraDeComprovacao indefinida = Exigir(Etapa, ClassificacaoDeProtecao.Sensivel, (Escola, "PRIVADA"), (Deficiencia, "FISICA"));

        DocumentosDaEtapa apurados = DaEtapa(indefinida).ApurarComDocumentos(Respondido((Escola, "PUBLICA")), Nada, new HashSet<Guid>()).Value!;

        apurados.Documentos.Should().ContainSingle().Which.Should().Match<DocumentoAvaliado>(documento => apurados.Indefinida(documento));
        apurados.Dados.DoCandidato.Should().BeEmpty();
    }

    [Theory(DisplayName = "Quem não é do público não tem documento nem dado; quando não se sabe se é, as exigências vêm indefinidas, sem dado")]
    [InlineData("VISUAL", false)]
    [InlineData(null, true)]
    public void Publico_NaoCumpridoOuIndefinido_NaoAbreDado(string? deficiencia, bool indefinido)
    {
        RegraDeComprovacao exigencia = Exigir(Etapa, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"));
        ConfiguracaoPublicada configuracao = Configuracao(exigencia);
        DadosQueAEtapaAnalisa daEtapa = new(ExibicaoDeTeste.Quando(Deficiencia, Operador.Igual, "FISICA"),
            ExigenciasDaBanca.SoDaEtapa(configuracao, Etapa), configuracao, SemCalculados, FasePosteriorDeTeste.Nenhuma(configuracao));

        DocumentosDaEtapa apurados = daEtapa.ApurarComDocumentos(
            deficiencia is null ? Respondido((Escola, "PUBLICA")) : Respondido((Escola, "PUBLICA"), (Deficiencia, deficiencia)), Nada, new HashSet<Guid>()).Value!;

        apurados.PublicoIndefinido.Should().Be(indefinido);
        apurados.Documentos.Should().HaveCount(indefinido ? 1 : 0).And.OnlyContain(documento => apurados.Indefinida(documento));
        apurados.Dados.Should().BeSameAs(DadosAnalisados.Nenhum);
    }

    [Theory(DisplayName = "A comprovação traz as regras de toda a versão, e não só as da etapa, mesmo para quem não é do público")]
    [InlineData("FISICA")]
    [InlineData("VISUAL")]
    public void Comprovacao_TrazAsRegrasDeTodaAVersao(string deficiencia)
    {
        RegraDeComprovacao deOutraEtapa = Exigir(OutraEtapa, ClassificacaoDeProtecao.Pessoal);
        ConfiguracaoPublicada configuracao = Configuracao(Exigir(Etapa, ClassificacaoDeProtecao.Pessoal), deOutraEtapa);
        DadosQueAEtapaAnalisa daEtapa = new(ExibicaoDeTeste.Quando(Deficiencia, Operador.Igual, "FISICA"),
            ExigenciasDaBanca.SoDaEtapa(configuracao, Etapa), configuracao, SemCalculados, FasePosteriorDeTeste.Nenhuma(configuracao));

        DocumentosDaEtapa apurados = daEtapa.ApurarComDocumentos(Respondido((Deficiencia, deficiencia)), Nada, new HashSet<Guid>()).Value!;

        apurados.Comprovacao.DocumentoDa(deOutraEtapa.DocumentoExigido!.Id).Should().BeSameAs(deOutraEtapa.DocumentoExigido);
    }

    [Fact(DisplayName = "A avaliação que falha devolve a falha, e não uma lista sem documentos")]
    public void Avaliacao_Falha_DevolveAFalha()
    {
        RegraDeComprovacao repetida = Exigir(Etapa, ClassificacaoDeProtecao.Pessoal);

        Result<DocumentosDaEtapa> apurados = DaEtapa(repetida, repetida).ApurarComDocumentos(Respondido(), Nada, new HashSet<Guid>());

        apurados.IsFailure.Should().BeTrue();
    }

    private static readonly Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> Nada = [];

    private static readonly Dictionary<string, ClassificacaoDeProtecao> SemCalculados = [];

    private static Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> Entregue(RegraDeComprovacao regra) =>
        new() { [regra.DocumentoExigido!.Id] = [new ApresentacaoDocumento(Guid.CreateVersion7())] };

    private static RegraDeComprovacao UmDos(params RegraDeComprovacao[] itens) => Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, itens);

    private static RegraDeComprovacao Grupo(FormaDeComprovacao forma, int? minimo, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.ReidratarGrupo(Guid.CreateVersion7(), 0, new(forma, minimo, null), [], itens, null);

    private static DadosQueAEtapaAnalisa DaEtapa(params RegraDeComprovacao[] exigencias)
    {
        ConfiguracaoPublicada configuracao = Configuracao(exigencias);
        return new(null, ExigenciasDaBanca.SoDaEtapa(configuracao, Etapa), configuracao, SemCalculados, FasePosteriorDeTeste.Nenhuma(configuracao));
    }

    private static ConfiguracaoPublicada Configuracao(params RegraDeComprovacao[] exigencias) => ConfiguracaoPublicadaDeTeste.ComExigencias(
        VersoesPublicadasDeTeste.Versao([], [Campo(Deficiencia, "SENSIVEL"), Campo(Escola, "PESSOAL")]), exigencias);

    private static DadoColetado Campo(string codigo, string classe) =>
        DadoColetadoDeTeste.Coletando(codigo, 1).ComClassificacao(classe).Construir();

    private static AvaliacaoFormulario Respondido(params (string Dado, string Valor)[] dados) => new(
        dados.ToDictionary(static dado => dado.Dado, static dado => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(dado.Valor)), StringComparer.Ordinal),
        [], [], [], []);
}
