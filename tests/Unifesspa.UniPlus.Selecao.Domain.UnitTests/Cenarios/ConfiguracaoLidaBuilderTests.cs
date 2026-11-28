namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.ProcessoComRecursoDeTeste;

public sealed class ConfiguracaoLidaBuilderTests
{
    private static readonly ProcessoSeletivo Processo = ProcessoConformeFactory.Criar();

    private static string[] Causas(ConfiguracaoDeclarada configuracao) => Codigos(Processo, configuracao, CadastrosDeTeste.Para(Processo));

    [Fact(DisplayName = "A configuração lida sem diferença repete a do processo e é conforme")]
    public void Montar_SemDiferenca_RepeteADoProcessoEEConforme()
    {
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(Processo).Montar();

        lida.Cronograma.CronogramaFases.Should().Equal(Processo.CronogramaFases);
        lida.Avaliacao.Etapas.Should().Equal(Processo.Etapas);
        lida.Identidade.IdentificadorLegivel.Should().Be(Processo.Identidade.IdentificadorLegivel);
        Causas(lida).Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem identificador, a conferência recusa só a falta do identificador legível")]
    public void SemIdentificador_ConferenciaRecusaOIdentificador()
    {
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(Processo).SemIdentificador().Montar();

        lida.Identidade.IdentificadorLegivel.Should().BeNull();
        Causas(lida).Should().Equal("ProcessoSeletivo.IdentificadorLegivelAusente");
    }

    [Fact(DisplayName = "Sem localidade, a conferência recusa só a falta da localidade")]
    public void SemLocalidade_ConferenciaRecusaALocalidade()
    {
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(Processo).SemLocalidade().Montar();

        lida.Cronograma.Localidade.Should().BeNull();
        Causas(lida).Should().Equal("ProcessoSeletivo.LocalidadeAusente");
    }

    [Fact(DisplayName = "Sem o algoritmo de contagem, a conferência recusa só a convenção de contagem dos prazos")]
    public void SemAlgoritmoDeContagem_ConferenciaRecusaAConvencao()
    {
        ProcessoSeletivo processo = ProcessoComRecursoDeTeste.Criar();

        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Para(processo);
        string[] semDefeito = Codigos(processo, processo.Declaracao(), cadastros);

        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(processo).SemAlgoritmoDeContagem().Montar();

        lida.Cronograma.AlgoritmoContagemPrazo.Should().BeNull();
        Acrescentados(semDefeito, Codigos(processo, lida, cadastros)).Should().Equal("ProcessoSeletivo.AlgoritmoContagemPrazoNaoDeclarado");
    }

    [Fact(DisplayName = "Sem etapas, a conferência recusa só a avaliação sem etapa")]
    public void SemEtapas_ConferenciaRecusaAAvaliacaoSemEtapa()
    {
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(Processo).SemEtapas().Montar();

        lida.Avaliacao.Etapas.Should().BeEmpty();
        Causas(lida).Should().Equal("ProcessoSeletivo.AvaliacaoSemEtapa");
    }

    [Fact(DisplayName = "Sem a declaração da prova presencial, a conferência a recusa")]
    public void SemProvaPresencial_ConferenciaRecusaAProvaPorDeclarar()
    {
        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(Processo).SemProvaPresencial().Montar();

        lida.ProvaPresencial.Should().BeNull();
        Causas(lida).Should().Equal("ProvaPresencial.PorDeclarar");
    }

    [Fact(DisplayName = "Trocar a fase pela que tem o período invertido mantém a posição dela e a conferência recusa só o período")]
    public void TrocandoFase_PeriodoInvertido_MantemAPosicaoERecusaOPeriodo()
    {
        FaseCronograma invertida = FaseReidratadaBuilder.De(Processo.CronogramaFases.Single())
            .ComPeriodo(new DateTimeOffset(2027, 3, 10, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2027, 3, 5, 0, 0, 0, TimeSpan.Zero)).Montar();

        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(Processo).TrocandoFase(invertida.Codigo, invertida).Montar();

        lida.Cronograma.CronogramaFases.Should().Equal(invertida);
        Causas(lida).Should().Equal("FaseCronograma.JanelaInvertida");
    }

    [Fact(DisplayName = "A fase e a etapa acrescentadas entram depois das que o processo declara")]
    public void ComFaseEComEtapa_EntramDepoisDasDoProcesso()
    {
        FaseCronograma fase = new ModeloDeFase("PROVA", 2).Janela(10, 12).Adotada();
        EtapaProcesso etapa = new ModeloDeEtapa("Redação") { Ordem = 2 }.Adotada();

        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(Processo).ComFase(fase).ComEtapa(etapa).Montar();

        lida.Cronograma.CronogramaFases.Should().Equal([.. Processo.CronogramaFases, fase]);
        lida.Avaliacao.Etapas.Should().Equal([.. Processo.Etapas, etapa]);
    }

    [Fact(DisplayName = "A origem informada chega à configuração e o processo de partida não muda")]
    public void ComOrigem_ChegaAConfiguracaoESemAlterarOProcesso()
    {
        OrigemNoDocumento origem = DeclaracoesAdotadasDeTeste.ComPartesRecusadas("fases");
        int fasesAntes = Processo.CronogramaFases.Count;

        ConfiguracaoDeclarada lida = ConfiguracaoLidaBuilder.Do(Processo).SemEtapas().ComOrigem(origem).Montar();

        lida.Origem.Should().BeSameAs(origem);
        Processo.Etapas.Should().NotBeEmpty();
        Processo.CronogramaFases.Should().HaveCount(fasesAntes);
    }
}
