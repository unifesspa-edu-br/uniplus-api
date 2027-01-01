namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static CenarioDoResultadoDaChamada;

public sealed class LocalizacaoDaChamadaPeloItemTests
{
    [Fact]
    public async Task LocalizarPeloItem_ComRetificacao_UsaFaseVigenteEItemFixado()
    {
        CenarioDoResultadoDaChamada cenario = new();
        FaseCronograma fase = FaseDeHabilitacao();
        VersaoConfiguracao versao = cenario.Publicar(new(fase));
        ChamadaPublicadaView chamada = cenario.Chamar(versao);
        FaseCronograma atual = FaseDeHabilitacao(fase.TipoFaseOrigemId);
        cenario.Publicar(new(atual) { VigenteAPartirDe = Publicacao.AddDays(1) });
        string item = IdentidadeDoItemDoEdital.DaFase(fase, fase.Produtos.Single()).Chave;

        ChamadaLocalizada localizada = (await cenario.Localizacao().LocalizarPeloItemAsync(
            cenario.ProcessoId, chamada.ChamadaId, item, cenario.Agora, CancellationToken.None)).Value!;

        localizada.Origem.Fase.FaseId.Should().Be(atual.Id);
        localizada.Versao.Congelada.Should().BeSameAs(versao);
        localizada.Produto.ItemId.Should().Be(fase.Produtos.Single().Id);
    }

    [Fact]
    public async Task LocalizarPeloItem_ItemInexistente_NaoLeConvocados()
    {
        CenarioDoResultadoDaChamada cenario = new();
        VersaoConfiguracao versao = cenario.Publicar(new(FaseDeHabilitacao()));
        ChamadaPublicadaView chamada = cenario.Chamar(versao);

        Result<ChamadaLocalizada> resultado = await cenario.Localizacao().LocalizarPeloItemAsync(
            cenario.ProcessoId, chamada.ChamadaId, "item-inexistente", cenario.Agora, CancellationToken.None);

        resultado.Error.Should().Be(ResultadoDaChamadaErrors.NaoEncontrado());
        await cenario.Convocacoes.DidNotReceiveWithAnyArgs().DaChamadaAsync(default, default);
    }
}
