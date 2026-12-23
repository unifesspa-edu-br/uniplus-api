namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FormulariosAlcancadosPelaEtapaTests
{
    [Fact(DisplayName = "A etapa usa os formulários da fase dela, inclusive o facultativo, e os obrigatórios das fases anteriores")]
    public void De_FormulariosDaFaseEObrigatoriosAnteriores()
    {
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FaseCronograma chamada = BancasDaChamadaDeTeste.Fase();
        FaseCronograma posterior = FasePosterior();
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null);
        ConfiguracaoPublicada formularios = VersoesPublicadasDeTeste.Versao(
        [
            Formulario("INSCRICAO", inscricao), Formulario("PESQUISA", inscricao, obrigatorio: false),
            Formulario("HABILITACAO", chamada), Formulario("COMPLEMENTO", chamada, obrigatorio: false),
            Formulario("MATRICULA", posterior),
        ], [], [], [inscricao, posterior]);

        FormulariosAlcancadosPelaEtapa
            .De(BancasDaChamadaDeTeste.Configuracao(chamada, [etapa], new Dictionary<string, string[]?>(), formularios), etapa.Id)
            .Should().BeEquivalentTo(["INSCRICAO", "HABILITACAO", "COMPLEMENTO"]);
    }

    private static FormularioProcesso Formulario(string codigo, FaseCronograma fase, bool obrigatorio = true) => FormularioProcesso.Criar(
        new FormularioDeclarado(CodigoDoFormulario.Criar(codigo).Value!, fase.Id, obrigatorio), CronogramaDoProcesso.Do([fase]), null,
        FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.Habilitacao)).Value!;

    private static FaseCronograma FasePosterior() => FaseCronograma.Criar(
        ChaveLocal.Criar("fase_posterior").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.CreateVersion7(), "MATRICULA", OrigemDataFase.NaExecucao, agrupaEtapas: true,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(3, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Cga),
        new PublicacoesDaFase([], null), []).Value!;
}
