namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.VagasDoDocumentoDeTeste;

public sealed class RecusaDaOrdemDeRemanejamentoAntigaTests
{
    [Fact]
    public void Ler_OrdemAntiga_RecusaOCaminhoENaoMontaRemanejamento()
    {
        VagasNoDocumento vagas = Vagas(Distribuicao(0)) with { Cascata = Cascata(DestinosConformes()) };
        VagasLidas lidas = VagasLidas.Ler(Declaracoes(vagas), Cadastros());

        Causas(lidas.Origem.PartesRecusadas).Should().Equal(
            ("/ordemDeRemanejamento", PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita));
        lidas.Vagas.Cascata.Should().BeNull();
        lidas.Vagas.DistribuicaoVagas.Should().ContainSingle();
    }

    [Fact]
    public void Ler_SomentePreenchimento_NaoRecusaOrdemAntiga()
    {
        VagasNoDocumento vagas = Vagas(Distribuicao(0)) with { Preenchimento = new(null, [], null, [], null) };
        VagasLidas lidas = VagasLidas.Ler(Declaracoes(vagas), Cadastros());

        Causas(lidas.Origem.PartesRecusadas).Should().NotContain(causa =>
            causa.Codigo == PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita);
    }

    [Fact]
    public void Ler_OrdemAntigaEPreenchimentoInvalido_AcumulaAsRecusas()
    {
        VagasNoDocumento vagas = Vagas(Distribuicao(0)) with
        {
            Cascata = Cascata(DestinosConformes()),
            Preenchimento = new(null, [], null, [], null),
        };
        VagasLidas lidas = VagasLidas.Ler(Declaracoes(vagas), Cadastros());

        Causas(lidas.Origem.PartesRecusadas).First().Should().Be(
            ("/ordemDeRemanejamento", PreenchimentoDasVagasErrorCodes.OrdemDeRemanejamentoAntigaNaoAceita));
        Causas(lidas.Origem.PartesRecusadas).Should().Contain(causa => causa.Ponteiro!.StartsWith("/preenchimentoDasVagas", StringComparison.Ordinal));
    }
}
