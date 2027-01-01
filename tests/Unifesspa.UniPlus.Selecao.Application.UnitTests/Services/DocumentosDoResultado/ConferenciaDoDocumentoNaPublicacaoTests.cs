namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConferenciaDoDocumentoNaPublicacaoTests
{
    [Fact(DisplayName = "A ausência do documento impede a publicação")]
    public async Task Recusa_SemDocumento_InformaQueNaoFoiGerado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        DomainError? recusa = await Conferencia(cenario).RecusaAsync(null, cenario.Relogio.GetUtcNow(), CancellationToken.None);
        recusa?.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
    }

    [Fact(DisplayName = "O documento em geração impede a publicação")]
    public async Task Recusa_EmGeracao_InformaQueNaoFoiGerado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        DomainError? recusa = await Conferencia(cenario).RecusaAsync(cenario.Documento, cenario.Relogio.GetUtcNow(), CancellationToken.None);
        recusa?.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado);
    }

    [Fact(DisplayName = "O documento substituído está desatualizado")]
    public async Task Recusa_Substituido_InformaQueEstaDesatualizado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        await cenario.GerarAsync();
        cenario.Documento.EncerrarPorNovaEmissao(cenario.Relogio.GetUtcNow());
        DomainError? recusa = await Conferencia(cenario).RecusaAsync(cenario.Documento, cenario.Relogio.GetUtcNow(), CancellationToken.None);
        recusa?.Code.Should().Be(PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado);
    }

    [Theory(DisplayName = "O documento pronto só é atual quando a origem e os dados permanecem iguais")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Recusa_Pronto_ConfereOsDados(bool mudou)
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        await cenario.GerarAsync();
        if (mudou) cenario.Origem.Resumo = "dados-alterados";
        DomainError? recusa = await Conferencia(cenario).RecusaAsync(cenario.Documento, cenario.Relogio.GetUtcNow(), CancellationToken.None);
        recusa?.Code.Should().Be(mudou ? PublicacaoDoResultadoErrorCodes.DocumentoDesatualizado : null);
    }

    private static ConferenciaDoDocumentoNaPublicacao Conferencia(CenarioDaGeracaoDoDocumento cenario) =>
        new(new(cenario.Gravacao, new(cenario.Origem, cenario.Origem)), Substitute.For<IDocumentoAPublicarRepository>());
}
