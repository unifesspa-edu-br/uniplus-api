namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class BancaQueAnalisaCadastrosTests
{
    [Theory]
    [InlineData(ModoDeDeliberacao.AtoIndividual, true)]
    [InlineData(ModoDeDeliberacao.ColegiadaComVotacao, false)]
    public void QueAnalisa_BancaDeMerito_AnalisaNosDoisModosESoDistribuiNoAtoIndividual(ModoDeDeliberacao modo, bool distribui)
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar(modo: modo);
        ConfiguracaoPublicada configuracao = BancaQueAvaliaCadastrosDeTeste.Configuracao(banca);

        BancaQueAnalisaCadastros.QueAnalisa(configuracao, banca.Id).Should().NotBeNull();
        (BancaQueAnalisaCadastros.QueDistribui(configuracao, banca.Id) is not null).Should().Be(distribui);
    }
}
