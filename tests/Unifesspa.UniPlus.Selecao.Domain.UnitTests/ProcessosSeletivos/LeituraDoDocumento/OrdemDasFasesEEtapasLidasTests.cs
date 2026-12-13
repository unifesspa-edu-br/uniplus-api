namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class OrdemDasFasesEEtapasLidasTests
{
    [Fact]
    public void LerFases_SemOrdemInicial_UsaPosicaoMaisUm()
    {
        FasesLidas lidas = LeituraDasFases.Ler(Fases(), Cadastros());

        lidas.Fases.Select(static fase => (fase.Chave.Valor, fase.Ordem)).Should().Equal(("primeira", 1), ("segunda", 2), ("terceira", 3));
    }

    [Fact]
    public void LerFases_ComOrdemInicialCinco_UsaOrdemInicialMaisPosicao()
    {
        FasesLidas lidas = LeituraDasFases.Ler(Fases(), Cadastros(), ordemInicial: 5);

        lidas.Fases.Select(static fase => (fase.Chave.Valor, fase.Ordem)).Should().Equal(("primeira", 5), ("segunda", 6), ("terceira", 7));
    }

    [Fact]
    public void LerEtapas_SemOrdemInicial_UsaPosicaoMaisUm()
    {
        EtapasLidas lidas = LeituraDasEtapas.Ler(Etapas(), LeituraDasFases.Ler(Fases(), Cadastros()), CadastrosDasEtapas());

        lidas.Etapas.Select(static etapa => (etapa.Chave.Valor, etapa.Ordem)).Should().Equal(("primeira", 1), ("segunda", 2), ("terceira", 3));
    }

    [Fact]
    public void LerEtapas_ComOrdemInicialCinco_UsaOrdemInicialMaisPosicao()
    {
        EtapasLidas lidas = LeituraDasEtapas.Ler(Etapas(), LeituraDasFases.Ler(Fases(), Cadastros()), CadastrosDasEtapas(), ordemInicial: 5);

        lidas.Etapas.Select(static etapa => (etapa.Chave.Valor, etapa.Ordem)).Should().Equal(("primeira", 5), ("segunda", 6), ("terceira", 7));
    }

    private static FaseNoDocumento[] Fases() => [Fase(0, "primeira"), Fase(1, "segunda"), Fase(2, "terceira")];

    private static EtapaNoDocumento[] Etapas() => [Etapa(0, "primeira"), Etapa(1, "segunda"), Etapa(2, "terceira")];
}
