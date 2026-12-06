namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ProvaPresencial;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDaProtecaoDasExigencias
{
    internal const string DadoSensivel = "TIPO_DEFICIENCIA";
    internal const string DadoPessoal = "RENDA_PER_CAPITA";

    internal static readonly FormatosPermitidos Qualquer = FormatosPermitidos.Criar(true, null).Value!;

    internal static FaseCronograma Inscricao() => FaseCronograma.Criar(Unifesspa.UniPlus.Selecao.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), "INSCRICAO", OrigemDataFase.NoEdital, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(
            1, Inicio: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Fim: new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [ProdutoDaFase.Criar("INSCRICAO", PapelDaPublicacaoPrevista.Definitivo)], RegraRecurso: null),
        bancasRequeridas: []).Value!;

    internal static DadoColetado Dado(string codigo, int ordem, string classificacao) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao(classificacao).Construir();

    internal static DocumentoExigido Exigencia(
        Guid faseId, string tipo, ClassificacaoDeProtecao protecao, string[]? comprova = null, CondicaoGatilho[]? gatilho = null, bool baseLegalResolvida = false) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), tipo, tipo, "SAUDE", ProtecaoDoDocumentoDeTeste.De(protecao)))
            .ComMomento(new MomentoDaExigencia(faseId, null, FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao)))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(gatilho is { Length: > 0 } ? Aplicabilidade.Condicional : Aplicabilidade.Geral, gatilho ?? []))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, baseLegalResolvida ? [ApoioDosDocumentosExigidosDoProcessoSeletivo.BaseLegalResolvida()] : []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null, null))
            .ComDados(comprova)
            .Criar().Value!;

    internal static ProcessoSeletivo Processo(params Func<Guid, DocumentoExigido>[] exigencias)
    {
        FaseCronograma inscricao = Inscricao();
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(fase: inscricao);
        processo.DefinirItens([Dado(DadoSensivel, 0, "SENSIVEL")]).IsSuccess.Should().BeTrue();
        processo.DefinirDocumentosExigidos(
            [.. exigencias.Select((e, i) => RegraDeComprovacao.CriarRegraDeDocumento(e(inscricao.Id), i).Value!)])
            .IsSuccess.Should().BeTrue();
        return processo;
    }

    /// <summary>O catálogo como a publicação o lê: a renda per capita é derivada, e nenhum formulário a coleta.</summary>
    internal static readonly Dictionary<string, ClassificacaoDeProtecao> Catalogo = new(StringComparer.Ordinal)
    {
        [DadoSensivel] = ClassificacaoDeProtecao.Sensivel,
        [DadoPessoal] = ClassificacaoDeProtecao.Pessoal,
    };

    internal static readonly ProtecaoVigenteDasExigencias ComCatalogo = new(Catalogo, new Dictionary<Guid, ProtecaoDoDocumento>(), new HashSet<string>(), new HashSet<Guid>());


    internal static DocumentoExigido ExigenciaComBaseLegal(Guid faseId, string tipo, ClassificacaoDeProtecao protecao, string[]? comprova = null, CondicaoGatilho[]? gatilho = null) =>
        Exigencia(faseId, tipo, protecao, comprova, gatilho, baseLegalResolvida: true);
}
