namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class MontagemDeProjecaoDoFormulario
{
    private const string Secao = "DADOS";

    private const string CodigoDaInscricao = "INSCRICAO";

    private const string CodigoDaHabilitacao = "HABILITACAO";

    /// <summary>
    /// As fases do processo e dois formulários dele: o de inscrição, ligado à fase que coleta inscrição, e o de habilitação,
    /// ligado a uma fase que não a coleta.
    /// </summary>
    internal sealed class Cenario
    {
        public Cenario()
        {
            Estrutura = ProcessoSeletivoConformeBuilder.Criar("PS 2026 — SiSU", out Guid faseDaInscricao);
            FaseDaHabilitacao = HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(2, codigo: "HABILITACAO");
            Fases = [.. Estrutura.CronogramaFases, FaseDaHabilitacao];
            Cronograma = CronogramaDoProcesso.Do(Fases);
            Inscricao = Formulario(CodigoDaInscricao, faseDaInscricao);
            Habilitacao = Formulario(CodigoDaHabilitacao, FaseDaHabilitacao.Id);
        }

        public ProcessoSeletivo Estrutura { get; }

        public FaseCronograma FaseDaHabilitacao { get; }

        public IReadOnlyList<FaseCronograma> Fases { get; }

        public CronogramaDoProcesso Cronograma { get; }

        public FormularioProcesso Inscricao { get; }

        public FormularioProcesso Habilitacao { get; }

        private FormularioProcesso Formulario(string codigo, Guid faseId) =>
            FormularioProcesso.Criar(
                new FormularioDeclarado(CodigoDoFormulario.Criar(codigo).Value!, faseId, Obrigatorio: true), Cronograma, null,
                [
                    PaginaDoFormulario.Criar(new PaginaEstrutura(Secao, 0, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
                    PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão e aceite", null, null).Value!,
                ]).Value!;
    }

    /// <summary>A configuração de um processo, como a configuração publicada ou a configuração viva a dão à projeção.</summary>
    internal sealed record Configuracao(
        Cenario Cenario,
        IReadOnlyList<FormularioProcesso> Formularios,
        IReadOnlyList<DadoColetado> Dados,
        IReadOnlyList<GrupoColetado> Grupos,
        IReadOnlyList<TermoExigidoFormulario> Termos)
    {
        public IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> Valores { get; init; } =
            new Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>(StringComparer.Ordinal);

        public IReadOnlyList<DefinicaoAgregado> Agregados { get; init; } = [];

        public IReadOnlyList<OpcaoDoDado> Opcoes { get; init; } = [];

        public FormularioApresentado? Projetar(string codigo)
        {
            ConfiguracaoPublicada configuracao = ConfiguracaoPublicadaDe(Cenario);
            EnvelopeReidratado envelope = new(
                configuracao,
                DadosEdital.Criar(
                    "001/2026", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), Guid.CreateVersion7()).Value!,
                new string('a', 64), "America/Sao_Paulo", retificacao: null, conformidade: null,
                dadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(ValoresSelecionaveisCongelados: Valores, AgregadosDosGrupos: Agregados));

            return ProjecaoDoFormularioApresentado.Projetar(
                CodigoDoFormulario.Criar(codigo).Value!, DefinicaoAvaliavelDoProcesso.DoCongelado(envelope).Value!, configuracao.Coleta, Cenario.Cronograma, datasDeReferenciaDosDados: []);
        }

        private ConfiguracaoPublicada ConfiguracaoPublicadaDe(Cenario cenario)
        {
            ProcessoSeletivo estrutura = cenario.Estrutura;
            return new ConfiguracaoPublicada(
                new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. cenario.Fases]),
                new AvaliacaoDeclarada([.. estrutura.Etapas], [.. estrutura.CriteriosDesempate], estrutura.Classificacao!),
                new VagasDeclaradas([.. estrutura.DistribuicaoVagas], new(1, false), estrutura.Fada is not null,
                    estrutura.Fada, null, estrutura.AtendimentoEspecializado!),
                new ExigenciasDeclaradas([.. estrutura.DocumentosExigidos], []),
                new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta(Dados, Grupos), Grupos, Formularios, Termos,
                    Opcoes, [], null),
                new DivulgacaoETaxaDeclaradas(null, null), null);
        }
    }

    internal static DadoColetado Campo(
        string codigo,
        int ordem,
        TipoDeCampo tipo,
        FormularioProcesso formulario,
        string? formato = null,
        string? pagina = Secao,
        (string Dado, object Valor)[]? quando = null) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem)
            .DoTipo(tipo)
            .ComFormato(formato)
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ExibidoQuando(quando is null ? null : ExibicaoDeTeste.QuandoTodas([.. quando.Select(static c => (c.Dado, Operador.Igual, c.Valor))]))
            .NaSecao(pagina)
            .Construir()
            .NoFormulario(formulario);

}
