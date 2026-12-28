namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class EditalComTodosOsRecursosDeTeste
{
    internal BancaDaEtapa SemRenda { get; } = BancasDaChamadaDeTeste.Banca("documental_sem_renda", TipoDeBanca.AnaliseDocumental);
    internal BancaDaEtapa ComRenda { get; } = BancasDaChamadaDeTeste.Banca("documental_com_renda", TipoDeBanca.AnaliseDocumental);
    internal BancaDaEtapa[] Hetero { get; } = CriarBancas("hetero", TipoDeBanca.Heteroidentificacao);
    internal BancaDaEtapa[] Biopsico { get; } = CriarBancas("biopsico", TipoDeBanca.AvaliacaoBiopsicossocial);
    internal BancaDaEtapa[] Recursos { get; } = CriarRecursos();
    internal EtapaProcesso Documental { get; private set; } = null!;
    internal EtapaProcesso Heteroidentificacao { get; private set; } = null!;
    internal EtapaProcesso Biopsicossocial { get; private set; } = null!;

    internal ConfiguracaoPublicada Publicar(HabilitacaoComRecursoDeTeste habilitacao)
    {
        DeclararRegras();
        ConfiguracaoPublicada baseDaFase = habilitacao.PublicarSemBancaDeRecurso(SemRenda, ComRenda);
        Documental = baseDaFase.Avaliacao.Etapas.Single();
        Heteroidentificacao = BancasDaChamadaDeTeste.Etapa(2, null, [.. Hetero, .. Recursos]);
        Biopsicossocial = BancasDaChamadaDeTeste.Etapa(3, null, Biopsico);
        return BancasDaChamadaDeTeste.Configuracao(baseDaFase.Cronograma.CronogramaFases[0],
            [Documental, Heteroidentificacao, Biopsicossocial], Modalidades());
    }

    private void DeclararRegras()
    {
        SemRenda.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.PropriaBanca);
        ComRenda.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.PropriaBanca);
        SemRenda.DeclararDistribuicaoDosCadastros(null, null, "banca documental", "QUEM_AVALIOU").IsSuccess.Should().BeTrue();
        ComRenda.DeclararDistribuicaoDosCadastros(null, null, "banca documental", "QUEM_AVALIOU").IsSuccess.Should().BeTrue();
        foreach (BancaDaEtapa banca in Biopsico)
        {
            banca.DeclararBancaQueJulgaORecurso(BancaQueJulgaORecurso.OutraBancaDaAnalise);
            banca.DeclararImpedimentoDeQuemAvaliou(true);
        }
    }

    private Dictionary<string, string[]?> Modalidades()
    {
        Dictionary<string, string[]?> modalidades = new() { [SemRenda.Chave.Valor] = ["AC", "LI_PPI"], [ComRenda.Chave.Valor] = ["LB_PPI"] };
        foreach (BancaDaEtapa banca in Hetero.Concat(Biopsico).Concat(Recursos)) { modalidades[banca.Chave.Valor] = ["LB_PPI"]; }
        return modalidades;
    }

    private static BancaDaEtapa[] CriarBancas(string nome, TipoDeBanca tipo) =>
        [BancasDaChamadaDeTeste.Banca($"{nome}_1", tipo), BancasDaChamadaDeTeste.Banca($"{nome}_2", tipo)];

    private static BancaDaEtapa[] CriarRecursos()
    {
        BancaDaEtapa[] bancas =
        [
            BancasDaChamadaDeTeste.Banca("recursos_hetero_1", TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia),
            BancasDaChamadaDeTeste.Banca("recursos_hetero_2", TipoDeBanca.AnaliseDeRecursos, PapelDaBanca.JulgaAPrimeiraInstancia),
        ];
        foreach (BancaDaEtapa banca in bancas) { banca.DeclararImpedimentoDeQuemAvaliou(true); }
        return bancas;
    }
}
