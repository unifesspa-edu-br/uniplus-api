namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Edicao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RetiradaDeLugaresNaRetificacaoTests
{
    [Theory]
    [InlineData("/cronograma/fases")]
    [InlineData("/etapas")]
    public void Conferir_RetiradaDeLugar_Aceita(string bloco) =>
        AlteracoesAceitasNaRetificacao.Conferir(new([new(bloco, "parte", null, bloco, TipoDaAlteracao.ParteRetirada)])).Should().BeEmpty();

    [Fact]
    public void Conferir_RetiradaDeOutroBloco_Recusa() =>
        AlteracoesAceitasNaRetificacao.Conferir(new([new("/identidade", "parte", null, "/identidade", TipoDaAlteracao.ParteRetirada)])).Should().ContainSingle();

    [Fact]
    public void ListaDasAlteracoesAceitas_IncluiRetiradaDeLugar() =>
        AlteracoesAceitasNaRetificacao.ListaDasAlteracoesAceitas.Should().Contain("retirada de fase e de etapa que ainda não começaram");

    [Fact]
    public void Cronograma_RetiradasEChaveDesconhecida_EncontraEntidadesExistentes()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(ConfiguracaoLidaDeTeste.DocumentoComMotivos()).Configuracao;
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases[0];
        EtapaProcesso etapa = configuracao.Avaliacao.Etapas[0];
        CronogramaRetificado cronograma = new(new([new("/cronograma/fases", fase.Chave.Valor, null, "/cronograma/fases", TipoDaAlteracao.ParteRetirada),
            new("/etapas", etapa.Chave.Valor, null, "/etapas", TipoDaAlteracao.ParteRetirada),
            new("/etapas", "inexistente", null, "/etapas", TipoDaAlteracao.ParteRetirada)]), configuracao);
        cronograma.FasesQueSaem.Should().Equal(fase);
        cronograma.EtapasQueSaem.Should().Equal(etapa);
        cronograma.HaRetiradas.Should().BeTrue();
    }

    [Fact]
    public void Cronograma_SemRetiradas_NaoApresentaPartes()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(ConfiguracaoLidaDeTeste.DocumentoComMotivos()).Configuracao;
        CronogramaRetificado cronograma = new(new([]), configuracao);
        cronograma.HaRetiradas.Should().BeFalse();
        cronograma.FasesQueSaem.Should().BeEmpty();
        cronograma.EtapasQueSaem.Should().BeEmpty();
        BancaRetirada.DosLugaresRetirados(new([]), configuracao).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TrocaDasFases_ComRetiradaEInclusao_ConservaAsPartes(bool incluir)
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaDeTeste.LerConfiguracao(ConfiguracaoLidaDeTeste.DocumentoComMotivos()).Configuracao;
        FaseCronograma retirada = configuracao.Cronograma.CronogramaFases[0];
        FaseCronograma nova = configuracao.Cronograma.CronogramaFases[1];
        CronogramaRetificado cronograma = new(new([new("/cronograma/fases", retirada.Chave.Valor, null, "/cronograma/fases", TipoDaAlteracao.ParteRetirada)]), configuracao);
        Troca<FaseCronograma> troca = cronograma.TrocaDasFases(incluir ? [nova] : []);
        troca.Saem.Should().BeEquivalentTo([retirada]);
        troca.Entram.Should().Equal(incluir ? [nova] : []);
    }
}
