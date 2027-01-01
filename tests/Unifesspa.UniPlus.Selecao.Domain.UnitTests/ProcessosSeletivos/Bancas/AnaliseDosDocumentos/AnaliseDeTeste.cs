namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ParecerDeTeste;

/// <summary>As exigências de um cadastro fictício, as regras de que elas saem e o que foi enviado.</summary>
internal static class AnaliseDeTeste
{
    /// <summary>O grupo do formulário que se repete por pessoa da família.</summary>
    internal const string Familia = "FAMILIA";

    private const string DadoNaoInformado = "DADO_NAO_INFORMADO";
    private const string DadoInformadoComoFalso = "DADO_INFORMADO_COMO_FALSO";
    private static readonly Guid FaseId = Guid.CreateVersion7();

    internal static DocumentoExigido Documento(bool obrigatorio = true, string? consequencia = null) =>
        Documento(EtapaDaBancaId, new(Aplicabilidade.Geral, []), new(obrigatorio, consequencia, []));

    internal static DocumentoExigido DocumentoDaEtapa(Guid? etapaId, bool obrigatorio = true) =>
        Documento(etapaId, new(Aplicabilidade.Geral, []), new(obrigatorio, null, []));

    /// <summary>Um documento obrigatório que tem ou não prazo de emissão e que precisa ou não estar válido.</summary>
    internal static DocumentoExigido DocumentoComDatas(bool comPrazoDeEmissao = true, bool exigeValido = true)
    {
        PrazoDeEmissaoBuilder prazo = new();
        ValidadeDoDocumentoBuilder validade = new();
        return new DocumentoExigidoBuilder().ComMomento(new(FaseId, EtapaDaBancaId, FormularioDeTeste.FormularioDaInscricao))
            .ComPrazoDeEmissao((comPrazoDeEmissao ? prazo : prazo.SemPrazo()).Construir())
            .ComValidade((exigeValido ? validade : validade.NaoExige()).Construir()).Construir();
    }

    /// <summary>Um documento de que falta uma resposta para saber se ele se aplica à pessoa candidata.</summary>
    internal static DocumentoExigido DocumentoIndeterminado(Guid? etapaId = null) => DocumentoCondicional(DadoNaoInformado, etapaId);

    internal static DocumentoExigido DocumentoQueNaoSeAplica() => DocumentoCondicional(DadoInformadoComoFalso);

    private static DocumentoExigido DocumentoCondicional(string dado, Guid? etapaId = null) => Documento(etapaId ?? EtapaDaBancaId,
        new(Aplicabilidade.Condicional, [CondicaoGatilho.Criar(0, dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!]),
        new(true, null, []));

    private static DocumentoExigido Documento(Guid? etapaId, AplicabilidadeDaExigencia aplicabilidade, IndeferimentoDoDocumento indeferimento) =>
        new DocumentoExigidoBuilder().ComMomento(new(FaseId, etapaId, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(aplicabilidade).ComIndeferimento(indeferimento).Construir();

    internal static RegraDeComprovacao RegraDe(DocumentoExigido documento, string? repeticao = null, int? quantidade = null) =>
        RegraDeComprovacao.CriarRegraDeDocumento(documento, 0, quantidade, grupoDoFormularioParaRepeticao: repeticao).Value!;

    internal static RegraDeComprovacao BastaUm(params RegraDeComprovacao[] itens) => Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, null, null, itens);

    internal static RegraDeComprovacao BastaUmPorPessoaDaFamilia(params RegraDeComprovacao[] itens) =>
        Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, null, Familia, itens);

    internal static RegraDeComprovacao BastaUmComConsequencia(string consequencia, params RegraDeComprovacao[] itens) =>
        Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, consequencia, null, itens);

    internal static RegraDeComprovacao Todos(params RegraDeComprovacao[] itens) => Grupo(FormaDeComprovacao.TodosOsItens, null, null, itens);

    internal static RegraDeComprovacao TodosPorPessoaDaFamilia(params RegraDeComprovacao[] itens) =>
        Grupo(FormaDeComprovacao.TodosOsItens, null, Familia, itens);

    /// <summary>O grupo que exige duas alternativas e elimina quem não as tem.</summary>
    internal static RegraDeComprovacao PeloMenosDuas(params RegraDeComprovacao[] itens) =>
        Grupo(FormaDeComprovacao.QuantidadeMinimaDeItens, "ELIMINA_DO_PROCESSO", null, itens, quantidade: 2);

    private static RegraDeComprovacao Grupo(
        FormaDeComprovacao forma, string? consequencia, string? repeticao, RegraDeComprovacao[] itens, int? quantidade = null) =>
        RegraDeComprovacao.CriarGrupo(new(forma, quantidade, consequencia), 0, [], itens, repeticao).Value!;

    internal static ExigenciaDoCadastro Enviada(DocumentoExigido documento, string? ocorrenciaId = null) =>
        new(documento.Id, ocorrenciaId, documento.ExigidoNaEtapaId, documento.Obrigatorio, Dispensada: false, TemArquivo: true);

    internal static ExigenciaDoCadastro NaoEnviada(DocumentoExigido documento, string? ocorrenciaId = null) =>
        Enviada(documento, ocorrenciaId) with { TemArquivo = false };

    internal static ExigenciaDoCadastro Dispensada(DocumentoExigido documento, string? ocorrenciaId = null) =>
        NaoEnviada(documento, ocorrenciaId) with { Dispensada = true };

    /// <summary>A análise da banca sobre as exigências informadas, enviadas ou não, segundo as regras.</summary>
    internal static ItensDaAnalise Analise(IReadOnlyList<RegraDeComprovacao> regras, params ExigenciaDoCadastro[] exigencias) =>
        ItensDaAnalise.DaEtapa(EtapaDaBancaId, AvaliacaoId, exigencias, Comprovacao(regras, exigencias));

    internal static ComprovacaoDoCadastro Comprovacao(
        IReadOnlyList<RegraDeComprovacao> regras, IReadOnlyList<ExigenciaDoCadastro> exigencias, params Guid[] deFasePosterior) =>
        ComprovacaoDoCadastro.De(RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(regras), Formulario(exigencias),
            exigencias.Where(static exigencia => exigencia.TemArquivo).GroupBy(static exigencia => exigencia.ExigenciaId).ToDictionary(
                static enviadas => enviadas.Key,
                static enviadas => (IReadOnlyList<ApresentacaoDocumento>)[.. enviadas.Select(
                    static enviada => new ApresentacaoDocumento(Guid.CreateVersion7(), OcorrenciaId: enviada.OcorrenciaId))]),
            ExigenciasQueAguardamDados.DeTodasAsPessoas(deFasePosterior)).Value!;

    private static AvaliacaoFormulario Formulario(IReadOnlyList<ExigenciaDoCadastro> exigencias)
    {
        Dictionary<string, DadoResolvido> semDados = new(StringComparer.Ordinal);
        AvaliacaoOcorrencia[] pessoas = [.. exigencias.Select(static exigencia => exigencia.OcorrenciaId).OfType<string>().Distinct()
            .Select(id => new AvaliacaoOcorrencia(id, [], semDados, EstadoDado.Resolvido))];
        Dictionary<string, DadoResolvido> dados = new(StringComparer.Ordinal)
        {
            [DadoInformadoComoFalso] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)),
        };
        return new(dados, [], [], [new(Familia, "PAGINA", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido, true, true, pessoas)], []);
    }

    internal static ItemDaAnalise ItemDe(ItensDaAnalise analise, DocumentoExigido documento, string? ocorrenciaId = null) =>
        analise.ADecidir.Single(item => item.ExigenciaId == documento.Id && item.OcorrenciaId == ocorrenciaId);
}
