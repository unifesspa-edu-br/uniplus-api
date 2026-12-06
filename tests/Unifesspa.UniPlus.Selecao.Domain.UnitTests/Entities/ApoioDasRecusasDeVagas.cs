namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;


using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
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
        return ComOfertas(original, ofertas);
    }

    internal static ConfiguracaoDeclarada ComOfertas(ConfiguracaoDeclarada original, ConfiguracaoDistribuicaoVagas[] ofertas) =>
        original.ComVagas(new VagasDeclaradas(ofertas, original.Vagas.OpcoesDeCurso, original.Vagas.AplicaFada,
            original.Vagas.Fada, original.Vagas.Cascata, original.Vagas.AtendimentoEspecializado));

    internal static bool Painel(ConfiguracaoDeclarada configuracao, string codigo) =>
        Item(configuracao, CadastrosDeTeste.Para(ProcessoConformeFactory.Criar()), codigo).Ok;

    internal static ItemConformidade Item(ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros, string codigo) =>
        ChecklistDeConformidade.AvaliarConformidade(configuracao, cadastros).Single(item => item.Codigo == codigo);

    internal static ModalidadeSelecionada SemRemanejamento(string codigo) => ModalidadeSelecionada.Criar(
        ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.SuplementarAoTotal)
            with
        { BaseLegal = "base legal" }, 10).Value!;
}
