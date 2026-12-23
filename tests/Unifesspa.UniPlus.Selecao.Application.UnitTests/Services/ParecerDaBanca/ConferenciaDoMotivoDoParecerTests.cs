namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ParecerDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.ParecerDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

public sealed class ConferenciaDoMotivoDoParecerTests
{
    private const int NumeroDaVersao = 2;
    private readonly IMotivoDeDecisaoDoProcessoRepository _motivos = Substitute.For<IMotivoDeDecisaoDoProcessoRepository>();
    private readonly Guid _processo = Guid.NewGuid();
    private readonly LugarDaDecisao _lugar = LugarDaDecisao.DaFase(Guid.NewGuid());

    [Fact]
    public async Task ConferirAsync_MotivoEscolhidoNaVersaoParaOTipoEOLugar_DevolveAEscolha()
    {
        MotivoDeDecisaoDoProcesso escolha = Disponibilizar(TipoMotivoDeDecisao.Classificacao, _lugar);

        Result<MotivoDeDecisaoDoProcesso> resultado = await ConferirAsync(escolha.MotivoDeDecisaoOrigemId);

        resultado.Value.Should().BeSameAs(escolha);
    }

    [Fact]
    public async Task ConferirAsync_MotivoForaDasEscolhas_Recusa()
    {
        Disponibilizar(TipoMotivoDeDecisao.Classificacao, _lugar);

        DeveRecusar(await ConferirAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task ConferirAsync_MotivoEscolhidoParaOutroTipo_Recusa()
    {
        MotivoDeDecisaoDoProcesso escolha = Disponibilizar(TipoMotivoDeDecisao.HomologacaoDasInscricoes, _lugar);

        DeveRecusar(await ConferirAsync(escolha.MotivoDeDecisaoOrigemId));
    }

    [Fact]
    public async Task ConferirAsync_MotivoEscolhidoParaOutroLugar_Recusa()
    {
        MotivoDeDecisaoDoProcesso escolha = Disponibilizar(TipoMotivoDeDecisao.Classificacao, LugarDaDecisao.DaFase(Guid.NewGuid()));

        DeveRecusar(await ConferirAsync(escolha.MotivoDeDecisaoOrigemId));
    }

    [Fact]
    public async Task ConferirAsync_VersaoNaoPublicada_Recusa()
    {
        _motivos.ListarDaVersaoPublicadaAsync(_processo, NumeroDaVersao, Arg.Any<CancellationToken>())
            .Returns((IReadOnlyList<MotivoDeDecisaoDoProcesso>?)null);

        DeveRecusar(await ConferirAsync(Guid.NewGuid()));
    }

    [Fact(DisplayName = "A recusa do motivo fala da etapa quando é nela que se decide")]
    public async Task ConferirAsync_MotivoRecusadoNaEtapa_AMensagemDizEtapa()
    {
        Disponibilizar(TipoMotivoDeDecisao.Classificacao, _lugar);

        Result<MotivoDeDecisaoDoProcesso> resultado = await new ConferenciaDoMotivoDoParecer(_motivos).ConferirAsync(
            Guid.NewGuid(), _processo, NumeroDaVersao, TipoMotivoDeDecisao.Classificacao, LugarDaDecisao.DaEtapa(Guid.NewGuid()), CancellationToken.None);

        resultado.Error!.Code.Should().Be(ParecerDaInscricaoErrorCodes.MotivoNaoAceito);
        resultado.Error.Message.Should().Be("O motivo informado não pode ser usado nesta etapa.");
    }

    private MotivoDeDecisaoDoProcesso Disponibilizar(TipoMotivoDeDecisao tipo, LugarDaDecisao lugar)
    {
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new(tipo.Codigo(), "MOTIVO_TESTE", "Descrição do motivo", null, SentidoDoMotivo.Favoravel)).Value!;
        MotivoDeDecisaoDoProcesso escolha = MotivoDeDecisaoDoProcesso.Copiar(_processo, lugar, origem, NumeroDaVersao, null);
        _motivos.ListarDaVersaoPublicadaAsync(_processo, NumeroDaVersao, Arg.Any<CancellationToken>()).Returns([escolha]);
        return escolha;
    }

    private Task<Result<MotivoDeDecisaoDoProcesso>> ConferirAsync(Guid motivo) =>
        new ConferenciaDoMotivoDoParecer(_motivos).ConferirAsync(motivo, _processo, NumeroDaVersao, TipoMotivoDeDecisao.Classificacao, _lugar, CancellationToken.None);

    private static void DeveRecusar(Result<MotivoDeDecisaoDoProcesso> resultado)
    {
        resultado.Error!.Code.Should().Be(ParecerDaInscricaoErrorCodes.MotivoNaoAceito);
        resultado.Error.Message.Should().Be("O motivo informado não pode ser usado nesta fase.");
    }
}
