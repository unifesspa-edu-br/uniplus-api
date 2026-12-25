namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.AnaliseDosCadastros;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class EnviosDaInscricaoTests
{
    private static readonly Guid Inscricao = Guid.CreateVersion7();
    private static readonly Guid Convocacao = Guid.CreateVersion7();

    private readonly IComprovanteDaInscricaoRepository _comprovantes = Substitute.For<IComprovanteDaInscricaoRepository>();
    private readonly EnviosDaInscricao _envios;

    public EnviosDaInscricaoTests()
    {
        Emitir(daInscricao: 1, daConvocacao: 1);
        _envios = new(_comprovantes);
    }

    [Fact(DisplayName = "Sem comprovante novo depois da leitura, não chegou outro envio")]
    public async Task ChegouOutroDepoisAsync_NadaNovo_Nao()
    {
        EnviosVistos vistos = await _envios.LerAsync(Inscricao, CancellationToken.None);

        (await _envios.ChegouOutroDepoisAsync(vistos, CancellationToken.None)).Should().BeFalse();
        vistos.Should().Be(new EnviosVistos(Inscricao, 2));
    }

    [Theory(DisplayName = "Um envio novo, da inscrição ou de convocação, é percebido depois da leitura")]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    public async Task ChegouOutroDepoisAsync_EnvioNovo_Sim(int daInscricao, int daConvocacao)
    {
        EnviosVistos vistos = await _envios.LerAsync(Inscricao, CancellationToken.None);
        Emitir(daInscricao, daConvocacao);

        (await _envios.ChegouOutroDepoisAsync(vistos, CancellationToken.None)).Should().BeTrue();
    }

    private void Emitir(int daInscricao, int daConvocacao)
    {
        _comprovantes.ObterEmissoesAsync(default!, default).ReturnsForAnyArgs(
            [.. Enumerable.Repeat(new EmissaoDoComprovante(Inscricao, default), daInscricao)]);
        _comprovantes.ContarComprovantesDasConvocacoesAsync(Inscricao, Arg.Any<CancellationToken>())
            .Returns([new ComprovantesDoFormularioNaConvocacao(Convocacao, "documentos", daConvocacao)]);
    }
}
