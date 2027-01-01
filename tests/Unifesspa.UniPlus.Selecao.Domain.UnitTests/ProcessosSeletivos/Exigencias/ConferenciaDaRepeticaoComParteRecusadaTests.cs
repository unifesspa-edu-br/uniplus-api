namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Exigencias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta.DocumentoDaColetaEDasExigenciasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ExigenciasLidasDeTeste;

/// <summary>
/// O grupo de repetição que o documento enviou com erro, ou dentro de um formulário recusado, não é acusado de inexistente: a causa
/// é a do grupo ou a do formulário. O grupo que de fato não existe continua recusado, inclusive quando um dado recusado tem o código
/// citado, e a recusa sai junto com a do documento.
/// </summary>
public sealed class ConferenciaDaRepeticaoComParteRecusadaTests
{
    private const string Familia = "COMPOSICAO_FAMILIAR";
    private const string Foto = "foto";
    private const string Rg = "rg_cada_membro";
    private const string FaseForaDoCronograma = "fase_digitada";
    private const string FaseInexistente = "fase_que_nao_existe";
    private const string GrupoInexistente = "grupo_que_nao_existe";
    private const string OutroGrupoInexistente = "outro_grupo_que_nao_existe";

    [Fact(DisplayName = "O grupo enviado com mínimo acima do máximo não é acusado de inexistente")]
    public void GrupoComMinimoAcimaDoMaximo_NaoAcusaInexistente()
    {
        ConfiguracaoDeclarada configuracao = LerCom(GrupoQueRepete(), DocumentosValidos(), FormularioDaInscricao().ComGrupos(GrupoComMinimoAcimaDoMaximo()));

        Conferir(configuracao).Should().BeEmpty();
        RecusasDaColeta(configuracao).Should().Equal(("/formularios/0/grupos/0/maximo", GrupoFormularioErrorCodes.ContagemIncoerente));
    }

    [Fact(DisplayName = "O formulário recusado com erro próprio não deixa o grupo correto ser acusado de inexistente")]
    public void FormularioRecusado_NaoAcusaGrupoInexistente()
    {
        ConfiguracaoDeclarada configuracao = LerCom(GrupoQueRepete(), DocumentosValidos(),
            DoFormulario(0, ExigenciasLidasDeTeste.Formulario, FaseForaDoCronograma).ComGrupos(GrupoValido()));

        Conferir(configuracao).Should().BeEmpty();
        RecusasDaColeta(configuracao).Should().Equal(("/formularios/0/faseChave", FormularioProcessoErrorCodes.FaseForaDoCronograma));
    }

    [Fact(DisplayName = "O formulário cuja fase foi recusada na leitura não deixa o grupo correto ser acusado de inexistente")]
    public void FormularioDeFaseRecusada_NaoAcusaGrupoInexistente()
    {
        DeclaracoesDoDocumento declaracoes = new(Identificacao(),
            [Fase(0, ExigenciasLidasDeTeste.FaseDeInscricao, "INSCRICAO"), Fase(1, ExigenciasLidasDeTeste.FaseDeResultado, "TIPO_FORA_DO_CATALOGO")])
        {
            Etapas = [],
            Formularios = [DoFormulario(0, ExigenciasLidasDeTeste.Formulario, ExigenciasLidasDeTeste.FaseDeResultado).ComGrupos(GrupoValido())],
            Exigencias = new ExigenciasNoDocumento(DocumentosValidos(), [GrupoQueRepete()]),
        };
        ConfiguracaoDeclarada configuracao = LerConfiguracao(declaracoes);

        Conferir(configuracao).Should().BeEmpty();
    }

    [Fact(DisplayName = "Um dado recusado com o código do grupo citado não tira a recusa do grupo que não existe")]
    public void CodigoDeDadoRecusadoIgualAoGrupoCitado_ContinuaRecusado()
    {
        FormularioNoDocumento formulario = DoFormulario(0, ExigenciasLidasDeTeste.Formulario, ExigenciasLidasDeTeste.FaseDeInscricao)
            .ComItens(ColetaLidaDeTeste.Item(0, Familia, 0));
        ConfiguracaoDeclarada configuracao = LerCom(GrupoQueRepete(), DocumentosValidos(), formulario);

        ConferenciaEmPonteiro(configuracao).Should().Equal(
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    [Fact(DisplayName = "Um documento da regra recusado na leitura não adia a recusa do grupo que de fato não existe")]
    public void VariosDocumentosUmRecusado_DevolveAsDuas()
    {
        ConfiguracaoDeclarada configuracao = LerCom(RegraComGrupoInexistente(0, Folha(0, Foto), Folha(1, Rg)),
            [Exigencia(0, Foto, fase: FaseInexistente), Exigencia(1, Rg)], FormularioDaInscricao());

        ConferenciaEmPonteiro(configuracao).Should().Equal(
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
        RecusasDasExigencias(configuracao).Should().Equal(
            ("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "Regra de um só documento recusado devolve a recusa do grupo junto com a do documento")]
    public void UmSoDocumentoRecusado_DevolveAsDuas()
    {
        ConfiguracaoDeclarada configuracao = LerCom(RegraComGrupoInexistente(0, Folha(0, Foto)),
            [Exigencia(0, Foto, fase: FaseInexistente)], FormularioDaInscricao());

        ConferenciaEmPonteiro(configuracao).Should().Equal(
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
        RecusasDasExigencias(configuracao).Should().Equal(
            ("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "Regras retiradas e aceita intercaladas dão uma recusa de grupo por regra")]
    public void RegrasRetiradaEAceitaIntercaladas_UmaRecusaPorRegra()
    {
        RegraDeComprovacaoNoDocumento[] regras =
        [
            RegraComGrupoInexistente(0, Folha(0, Foto)),
            RegraComGrupoInexistente(1, Folha(0, Rg)),
            RegraComGrupoInexistente(2, Folha(0, Foto)),
        ];
        ConfiguracaoDeclarada configuracao = LerCom(regras, [Exigencia(0, Foto, fase: FaseInexistente), Exigencia(1, Rg)], FormularioDaInscricao());

        ConferenciaEmPonteiro(configuracao).Should().Equal(
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente),
            ("/documentosExigidos/regrasDeComprovacao/1/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente),
            ("/documentosExigidos/regrasDeComprovacao/2/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
        RecusasDasExigencias(configuracao).Should().Equal(
            ("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "Regras retiradas e aceita com campo de fase posterior dão as causas na ordem das regras")]
    public void RegrasRetiradasEAceitaComCampoDeFasePosterior_DaoAsCausasNaOrdemDasRegras()
    {
        RegraDeComprovacaoNoDocumento[] regras =
        [
            RegraComGrupoInexistente(0, Folha(0, Foto)),
            RegraComGrupo(1, Familia, Folha(0, Rg)),
            RegraComGrupo(2, OutroGrupoInexistente, Folha(0, Foto)),
        ];
        ConfiguracaoDeclarada configuracao = LerCom(regras, [Exigencia(0, Foto, fase: FaseInexistente), Exigencia(1, Rg)], FormularioDaInscricao());

        RecusasCompletas(configuracao, CatalogoComCampoEmFasePosterior()).Should().Equal(
            ("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente),
            ("/documentosExigidos/regrasDeComprovacao/1/grupoDoFormularioParaRepeticao", ProcessoSeletivoErrorCodes.DadoConhecidoEmFasePosterior),
            ("/documentosExigidos/regrasDeComprovacao/2/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    [Fact(DisplayName = "O item interno que declara grupo inexistente aponta o caminho dele")]
    public void ItemInternoDeclaraGrupoInexistente_ApontaOItem()
    {
        RegraDeComprovacaoNoDocumento regra = ExigenciasLidasDeTeste.Grupo(0, FormaDeComprovacao.TodosOsItens,
            Folha(0, Foto), Folha(1, Rg) with { GrupoDoFormularioParaRepeticao = GrupoInexistente });
        ConfiguracaoDeclarada configuracao = LerCom(regra, [Exigencia(0, Foto, fase: FaseInexistente), Exigencia(1, Rg)], FormularioDaInscricao());

        ConferenciaEmPonteiro(configuracao).Should().Equal(
            ("/documentosExigidos/regrasDeComprovacao/0/itens/1/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
        RecusasDasExigencias(configuracao).Should().Equal(
            ("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "Grupo correto com documento recusado devolve só a recusa do documento")]
    public void GrupoExistenteEDocumentoRecusado_SoORecusado()
    {
        ConfiguracaoDeclarada configuracao = LerCom(GrupoQueRepete(), [Exigencia(0, Foto, fase: FaseInexistente), Exigencia(1, Rg)], FormularioDaInscricao());

        Conferir(configuracao).Should().BeEmpty();
        RecusasDasExigencias(configuracao).Should().Equal(
            ("/documentosExigidos/exigencias/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact(DisplayName = "Grupo inexistente sem outro erro continua recusado")]
    public void GrupoInexistenteSemOutroErro_ContinuaRecusado()
    {
        ConfiguracaoDeclarada configuracao = LerCom(RegraComGrupoInexistente(0, Folha(0, Foto), Folha(1, Rg)), DocumentosValidos(), FormularioDaInscricao());

        ConferenciaEmPonteiro(configuracao).Should().Equal(
            ("/documentosExigidos/regrasDeComprovacao/0/grupoDoFormularioParaRepeticao", ValidadorRepeticaoPorGrupo.GrupoInexistente));
    }

    private static RegraDeComprovacaoNoDocumento GrupoQueRepete() =>
        ExigenciasLidasDeTeste.Grupo(0, FormaDeComprovacao.TodosOsItens, Folha(0, Foto), Folha(1, Rg)) with { GrupoDoFormularioParaRepeticao = Familia };

    private static RegraDeComprovacaoNoDocumento RegraComGrupoInexistente(int posicao, params RegraDeComprovacaoNoDocumento[] itens) =>
        ExigenciasLidasDeTeste.Grupo(posicao, FormaDeComprovacao.TodosOsItens, itens) with { GrupoDoFormularioParaRepeticao = GrupoInexistente };

    private static RegraDeComprovacaoNoDocumento RegraComGrupo(int posicao, string grupo, params RegraDeComprovacaoNoDocumento[] itens) =>
        ExigenciasLidasDeTeste.Grupo(posicao, FormaDeComprovacao.TodosOsItens, itens) with { GrupoDoFormularioParaRepeticao = grupo };

    private static ExigenciaNoDocumento[] DocumentosValidos() => [Exigencia(0, Foto), Exigencia(1, Rg)];

    private static GrupoNoDocumento GrupoValido() => ColetaLidaDeTeste.Grupo(0, Familia, 0, ColetaLidaDeTeste.Item(0, RendaDoMembro, 0));

    private static GrupoNoDocumento GrupoComMinimoAcimaDoMaximo() => GrupoValido() with { Minimo = "3", Maximo = "2" };

    private static FormularioNoDocumento FormularioDaInscricao() =>
        DoFormulario(0, ExigenciasLidasDeTeste.Formulario, ExigenciasLidasDeTeste.FaseDeInscricao).ComGrupos(GrupoValido());

    private static CatalogoDosDadosCitados CatalogoComCampoEmFasePosterior() => CatalogoDosDadosCitados.Vazio with
    {
        FaseDoCatalogoPorDado = new Dictionary<string, string>(StringComparer.Ordinal) { [RendaDoMembro] = "RESULTADO" },
    };

    private static ConfiguracaoDeclarada LerCom(RegraDeComprovacaoNoDocumento regra, ExigenciaNoDocumento[] exigencias, FormularioNoDocumento formulario) =>
        LerCom([regra], exigencias, formulario);

    private static ConfiguracaoDeclarada LerCom(RegraDeComprovacaoNoDocumento[] regras, ExigenciaNoDocumento[] exigencias, FormularioNoDocumento formulario) =>
        LerConfiguracao([formulario], new ExigenciasNoDocumento(exigencias, regras));

    private static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao) => Conferir(configuracao, CatalogoDosDadosCitados.Vazio);

    private static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao, CatalogoDosDadosCitados catalogo)
    {
        ConhecimentoDosDados conhecimento = ConhecimentoDosDados.Da(configuracao, catalogo);
        return ConferenciaDaRepeticaoPorGrupo.Conferir(conhecimento, RepeticaoDaExigencia.DaConfiguracao(configuracao));
    }

    private static (string? Ponteiro, string Codigo)[] ConferenciaEmPonteiro(ConfiguracaoDeclarada configuracao) =>
        ConferenciaEmPonteiro(configuracao, CatalogoDosDadosCitados.Vazio);

    private static (string? Ponteiro, string Codigo)[] ConferenciaEmPonteiro(ConfiguracaoDeclarada configuracao, CatalogoDosDadosCitados catalogo) =>
        [.. Conferir(configuracao, catalogo).Select(recusa => (PonteiroNoDocumento.Converter(recusa.Field, configuracao.Origem), recusa.Error.Code))];

    private static (string? Ponteiro, string Codigo)[] RecusasCompletas(ConfiguracaoDeclarada configuracao, CatalogoDosDadosCitados catalogo) =>
        [.. RecusasDasExigencias(configuracao), .. ConferenciaEmPonteiro(configuracao, catalogo)];

    private static (string? Ponteiro, string Codigo)[] RecusasDaColeta(ConfiguracaoDeclarada configuracao) =>
        [.. configuracao.Origem.PartesRecusadas
            .Where(static parte => parte.Causa.Field is { } campo && campo.StartsWith("/formularios/", StringComparison.Ordinal))
            .Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))];

    private static (string? Ponteiro, string Codigo)[] RecusasDasExigencias(ConfiguracaoDeclarada configuracao) =>
        [.. configuracao.Origem.PartesRecusadas
            .Where(static parte => parte.Causa.Field is { } campo && campo.StartsWith("/documentosExigidos/", StringComparison.Ordinal))
            .Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))];
}
