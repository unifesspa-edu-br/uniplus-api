namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AcessoPelaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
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

    [Theory(DisplayName = "A banca biopsicossocial de etapa é reconhecida por ato individual e por votação; a de outro tipo, não")]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, ModoDeDeliberacao.AtoIndividual, true)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, ModoDeDeliberacao.ColegiadaComVotacao, true)]
    [InlineData(TipoDeBanca.Heteroidentificacao, ModoDeDeliberacao.AtoIndividual, false)]
    public void QueFazemAvaliacaoBiopsicossocial_PeloTipoDaBanca(TipoDeBanca tipo, ModoDeDeliberacao modo, bool faz)
    {
        BancaDaEtapa banca = BancaQueAvaliaCadastrosDeTeste.Criar(tipo: tipo, modo: modo);

        BancaQueAnalisaCadastros.QueFazemAvaliacaoBiopsicossocial(BancaQueAvaliaCadastrosDeTeste.Configuracao(banca)).Any().Should().Be(faz);
    }
}
