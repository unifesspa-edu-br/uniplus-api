namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Dados.ApoioDasModalidadesOfertadas;

internal static class ApoioDasRecusasDeVagas
{
    internal static ConfiguracaoDistribuicaoVagas[] Ofertas(ModalidadeSelecionada[] primeira, ModalidadeSelecionada[] segunda) =>
        [Oferta(primeira, OfertaCursoDeTeste.Pedagogia), Oferta(segunda, OfertaCursoDeTeste.Medicina)];

    internal static ConfiguracaoDeclarada Configuracao(ConfiguracaoDistribuicaoVagas[] ofertas)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        VagasDeclaradas vagas = new(ofertas, original.Vagas.OpcoesDeCurso, original.Vagas.AplicaFada,
            original.Vagas.Fada, original.Vagas.Cascata, original.Vagas.AtendimentoEspecializado);
        return original.ComVagas(vagas);
    }

    internal static bool Painel(ConfiguracaoDeclarada configuracao, string codigo) =>
        ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Para(ProcessoConformeFactory.Criar()))
            .Single(item => item.Codigo == codigo).Ok;

    internal static ModalidadeSelecionada SemRemanejamento(string codigo) => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal)
            with
        { BaseLegal = "base legal" }, 10).Value!;
}
