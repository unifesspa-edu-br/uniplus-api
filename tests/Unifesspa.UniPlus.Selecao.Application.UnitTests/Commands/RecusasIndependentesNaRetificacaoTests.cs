namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

public sealed class RecusasIndependentesNaRetificacaoTests
{
    [Fact]
    public async Task DadoReclassificadoEVinculoInvalido_Acumulam()
    {
        CenarioDeRetificacaoPublicada cenario = ComFalha();
        cenario.Processo.CronogramaFases[0].RetificarPreAnalise("ausente");
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/cronograma/fases/0/etapaDePreAnaliseChave", "ProcessoSeletivo.VinculoDePreAnaliseIncoerente"),
            ("/formularios/0/itens/36/codigoDoDado", "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado"));
    }

    [Fact]
    public async Task DadoReclassificadoSozinho_RecusaSomenteODado()
    {
        CenarioDeRetificacaoPublicada cenario = ComFalha();
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("/formularios/0/itens/36/codigoDoDado", "ProcessoSeletivo.DadoColetadoNaoMaisDeclarado"));
    }

    [Fact]
    public async Task SemFalha_Retifica()
    {
        CenarioDeRetificacaoPublicada cenario = CenarioDeRetificacaoPublicada.Publicado();
        (Result resultado, _) = await cenario.RetificarAsync();
        resultado.Errors.Should().BeEmpty();
        resultado.IsSuccess.Should().BeTrue();
    }

    private static CenarioDeRetificacaoPublicada ComFalha() => CenarioDeRetificacaoPublicada.Publicado(
        new SituacaoDoDadoCitado { DadoCitadoReclassificadoNoCatalogo = true });
}
