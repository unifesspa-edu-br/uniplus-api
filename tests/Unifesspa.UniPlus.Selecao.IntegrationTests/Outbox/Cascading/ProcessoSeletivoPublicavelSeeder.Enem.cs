namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Leiautes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static partial class ProcessoSeletivoPublicavelSeeder
{
    private static void ConfigurarClassificacaoPeloEnem(ProcessoSeletivo processo, Dictionary<string, ReferenciaRegra> regras)
    {
        Exigir(processo.DefinirDistribuicaoVagas([DistribuicaoParaOEnem(regras)], DadosDeModalidadeDeTeste.DoCatalogo));
        Exigir(processo.DefinirClassificacao(ClassificacaoPeloEnem(regras)));
        Exigir(processo.DefinirFada(true, ConfiguracaoDoFada.Criar(
            regras[RegraDoFada.Multiplicativo.Codigo()], 1.20m, null, "SOLICITA_FATOR_ATENUACAO",
            new BaseLegalCongelada(Guid.CreateVersion7(), "PORTARIA_UNIFESSPA_NO_2514_2023", "PORTARIA", "Portaria Unifesspa nº 2514/2023", "Institui inclusão regional", [("1504208", "Marabá", "PA")])).Value!));
        Exigir(processo.DefinirOpcoesDoDado(EdicaoDoEnem.Dado,
            [new OpcaoNoDocumento(0, "2025", "ENEM 2025"), new OpcaoNoDocumento(1, "2026", "ENEM 2026")],
            null, 2, new(true, true, [], "Edições do ENEM"), CatalogoDeLeiautesDoInep.Padrao));
        Exigir(processo.DefinirCascataRemanejamento(CascataFederal(regras)));
    }

    private static ConfiguracaoDistribuicaoVagas DistribuicaoParaOEnem(Dictionary<string, ReferenciaRegra> regras) =>
        ConfiguracaoDistribuicaoVagas.Criar(Guid.CreateVersion7(), new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 80,
            PercentualDaReservaLegal = 0.5m,
            RegraDeDistribuicao = regras[RegraDeDistribuicaoDeVagas.Lei12711.Codigo()],
            RegraDeAjuste = regras["AJUSTE_VAGAS_ARTIGO_11_PARAGRAFO_UNICO"],
            ReferenciaDemografica = ReferenciaReservaDemograficaSnapshot.Criar(Guid.CreateVersion7(), "2022", 79m, 1.5m, 8.5m, "Censo 2022").Value!,
            Modalidades = [ModalidadeParaOEnem("AC"), .. ModalidadesFederaisLei12711.Codigos.Select(ModalidadeParaOEnem)],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina, GrupoAreaEnem = ("SAUDE_E_BIOLOGICAS", "Saúde e Biológicas") }).Value!;

    private static ModalidadeSelecionada ModalidadeParaOEnem(string codigo)
    {
        bool ampla = codigo == "AC";
        NaturezaLegalModalidade natureza = ampla ? NaturezaLegalModalidade.Ampla : NaturezaLegalModalidade.CotaReservada;
        PredicadoDnf regra = ampla ? PredicadoDnf.SemClausula : PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, CondicaoDnf.Criar(OpcaoPelasCotasDaLei.Dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;
        return ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, natureza,
            ampla ? ComposicaoVagasModalidade.RestanteDasVagasOfertadas : ComposicaoVagasModalidade.DentroDaReservaLegal) with
        { RegraRemanejamento = ampla ? null : RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento, RegraDeAplicabilidade = regra }).Value!;
    }

    private static ConfiguracaoCascataRemanejamento CascataFederal(Dictionary<string, ReferenciaRegra> regras) =>
        ConfiguracaoCascataRemanejamento.Criar(regras[CriterioDeRemanejamento.OrdemDaLei12711.Codigo()], "AC",
            [.. ModalidadesFederaisLei12711.Codigos.SelectMany(static origem => ModalidadesFederaisLei12711.Codigos
                .Where(destino => destino != origem).Select((destino, ordem) => DestinoRemanejamento.Criar(origem, ordem + 1, destino).Value!))]).Value!;

    private static ConfiguracaoClassificacao ClassificacaoPeloEnem(Dictionary<string, ReferenciaRegra> regras) =>
        ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = regras[RegraDeCalculoDaNota.MediaPonderada.Codigo()],
            RegraArredondamento = regras[RegraDeArredondamentoDaNota.Truncar.Codigo()],
            CasasArredondamento = 2,
            RegraOrdemAlocacao = regras[RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()],
            BaseadoEmEnem = true,
            ResolucaoPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Resolucao,
            QuadroPesoAreaEnem = QuadroPesoAreaEnemDeTeste.Completo(),
            EscalaNotaFinal = 100m,
        }).Value!;

    private static void DefinirEtapaDoEnem(ProcessoSeletivo processo)
    {
        EtapaProcesso etapa = EtapaProcesso.Criar(ChaveLocal.Criar("etapa_enem").Value!,
            new IdentificacaoDaEtapa("Nota do ENEM", CaraterEtapa.Classificatoria, TipoEtapaSnapshot.Criar(Guid.CreateVersion7(), "NOTA_ENEM", "Nota do ENEM", admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: true, exigeCorrecaoIndependente: false).Value!, 1, "IMPORTACAO_NOTAS_INEP"),
            new DeclaracaoDaAvaliacaoDaEtapa(1m, null, null, null, null, null, null)).Value!;
        Exigir(processo.DefinirEtapas([etapa], new([])));
    }

    private static void Exigir(Result resultado) => resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
}
