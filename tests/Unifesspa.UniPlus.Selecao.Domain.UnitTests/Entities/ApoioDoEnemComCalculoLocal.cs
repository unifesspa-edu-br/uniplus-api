namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioConformidadePublicabilidadeEstrutural;

/// <summary>
/// A classificação baseada em ENEM com cálculo local pelos pesos por área, montada sobre o processo conforme de
/// inscrição própria, que é onde as edições do ENEM se configuram e o candidato escolhe a sua.
/// </summary>
internal static class ApoioDoEnemComCalculoLocal
{
    internal static readonly (string? Codigo, string? Rotulo) GrupoHumanisticaI = ("HUMANISTICA_I", "Humanística I");

    internal static ConfiguracaoClassificacao ClassificacaoEnemLocal(IReadOnlyList<GrupoPesoAreaEnemCongelado> quadro) =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo(), 'a'),
            RegraArredondamento = Regra(RegraDeArredondamentoDaNota.Truncar.Codigo(), 'b'),
            CasasArredondamento = 2,
            RegraOrdemAlocacao = Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo(), 'c'),
            BaseadoEmEnem = true,
            ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
            QuadroPesoAreaEnem = quadro,
            EscalaNotaFinal = 100m,
        }).Value!;

    internal static ProcessoSeletivo ProcessoEnemLocal(
        IReadOnlyList<ConfiguracaoDistribuicaoVagas> ofertas,
        IReadOnlyList<GrupoPesoAreaEnemCongelado>? quadro = null,
        bool comConfirmacaoDoInep = false)
    {
        ProcessoSeletivo processo = ProcessoConformeComEtapaQueCompoeNota(comConfirmacaoDoInep);
        processo.DefinirDistribuicaoVagas(ofertas, DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        processo.DefinirClassificacao(ClassificacaoEnemLocal(quadro ?? QuadroPesoAreaEnemDeTeste.Completo()))
            .IsSuccess.Should().BeTrue();
        // Classificação baseada em ENEM exige ao menos uma edição admitida — sem
        // ela, o item "classificacao_edicao_enem_nao_declarada" ficaria vermelho e interferiria
        // nos testes desta classe, que focam nos itens do quadro de pesos por área.
        processo.DefinirOpcoesDoDado("EDICOES_DO_ENEM", [new(0, "2026", "2026")], null, 1, new(true, true, [], "Nome do dado"), CatalogoDeLeiautesDoInep.Padrao)
            .IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        processo.DefinirItens([CampoDaEdicaoDoEnem()]).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static readonly DateTimeOffset InicioDasInscricoes = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset FimDasInscricoes = new(2026, 1, 31, 0, 0, 0, TimeSpan.Zero);

    /// <summary>O campo em que o candidato escolhe, na inscrição, a edição do ENEM que a classificação usa.</summary>
    internal static DadoColetado CampoDaEdicaoDoEnem() =>
        DadoColetadoDeTeste.Coletando(EdicaoDoEnem.Dado, FormularioDeTeste.PrimeiraOrdemDeInscricao)
            .ComRotulo("Qual edição do ENEM você vai usar?")
            .DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComOrigem(OrigemValoresColeta.OpcoesDoProcesso)
            .Construir();

    /// <summary>
    /// Processo conforme com uma etapa que compõe nota e a fase que a agrupa: sem elas o
    /// divisor da média é zero e a publicação recusa antes, por outro item. A oferta tem um
    /// grupo do quadro de teste, que a classificação ENEM com cálculo local exige.
    /// </summary>
    internal static ProcessoSeletivo ProcessoConformeComEtapaQueCompoeNota(bool comConfirmacaoDoInep = false)
    {
        ProcessoSeletivo processo = ProcessoConforme([OfertaAmpla(10, GrupoTecnologica)], OrigemCandidatos.InscricaoPropria);
        RemoverFormularioDoRecurso(processo);
        FormularioDeTeste.TrocarCronograma(processo, [FaseCronograma.Criar(Unifesspa.UniPlus.Kernel.Domain.ValueObjects.ChaveLocal.Criar("fase").Value!,
                OrigensDoTipoDeFaseDeTeste.Da(
                    Guid.CreateVersion7(), "RESULTADO_FINAL", OrigemDataFase.NoEdital, agrupaEtapas: true, permitePedidoDeReenvio: false, coletaInscricao: true, coletaSolicitacaoIsencao: false),
                new DecisoesDeCronogramaDaFase(1, Inicio: InicioDasInscricoes, Fim: FimDasInscricoes, UnidadeResponsavel: UnidadesDeTeste.Ceps),
                ComConfirmacaoDoInep(HomologacaoDasInscricoesDeTeste.PublicacoesDaFaseQueHomologaComRecurso(formularioCodigo: FormularioDoRecurso), comConfirmacaoDoInep),
                bancasRequeridas: HomologacaoDasInscricoesDeTeste.BancasDaFaseQueHomologaComRecurso()).Value!]).IsSuccess.Should().BeTrue();
        DeclararFormularioDoRecurso(processo, processo.CronogramaFases.Single());
        processo.DefinirEtapas(
            [EtapaDeProvaObjetiva("Prova", CaraterEtapa.Classificatoria, 1, 1m, null, "RESULTADO_FINAL")], new([]))
            .IsSuccess.Should().BeTrue();
        FormularioDeTeste.GarantirFormularioDeInscricaoPropria(processo);
        return processo;
    }
}
