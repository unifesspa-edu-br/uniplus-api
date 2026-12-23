namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PreAnalise;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class BancasDaPreAnaliseTests
{
    private readonly BancaDaEtapa _analise = BancaQueAvaliaCadastrosDeTeste.Criar();
    private readonly BancaDaEtapa _preAnalise = BancaDePreAnaliseDeTeste.Criar();

    [Fact]
    public void QueABancaLe_AnaliseLigada_IncluiAPreAnaliseQueOEditalIndica() => BancasDaPreAnalise
        .QueABancaLe(ConfiguracaoComPreAnaliseLigadaDeTeste.Com(_analise, _preAnalise), _analise.Id)
        .Should().BeEquivalentTo([_analise.Id, _preAnalise.Id]);

    [Fact]
    public void QueABancaLe_AnaliseSemLigacao_SoAPropria() => BancasDaPreAnalise
        .QueABancaLe(BancaQueAvaliaCadastrosDeTeste.Configuracao(_analise), _analise.Id).Should().Equal(_analise.Id);

    [Fact]
    public void QueABancaLe_BancaDePreAnalise_SoAPropria() => BancasDaPreAnalise
        .QueABancaLe(ConfiguracaoComPreAnaliseLigadaDeTeste.Com(_analise, _preAnalise), _preAnalise.Id).Should().Equal(_preAnalise.Id);
}
