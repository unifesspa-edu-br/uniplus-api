namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDoArquivoDoDonoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Theory]
    [InlineData("outra-conta", false)]
    [InlineData("conta-1", true)]
    [InlineData("", false)]
    public async Task ResolverArquivoDoDonoAsync_SemVinculo_RecusaSemLerArquivo(string conta, bool outroProcesso)
    {
        Guid arquivo = Guid.CreateVersion7();
        Guid processo = outroProcesso ? Guid.CreateVersion7() : _cenario.ProcessoId;
        Result<ArquivoDaApresentacao> resultado = await _cenario.Acesso(_cenario.Usuario(conta))
            .ResolverArquivoDoDonoAsync(processo, arquivo, CancellationToken.None);
        resultado.Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().ObterArquivoAsync(default, default);
        if (string.IsNullOrWhiteSpace(conta)) _cenario.Inscricoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task ResolverArquivoDoDonoAsync_OutroCpf_RecusaSemLerArquivo()
    {
        ArquivoDaApresentacao arquivoDoDono = _cenario.ArquivoPendente(InscricaoEnviadaDeTeste.Enviar(_cenario.Rascunho()));
        IUserContext usuario = _cenario.Usuario("conta-1");
        usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        Result<ArquivoDaApresentacao> resultado = await _cenario.Acesso(usuario)
            .ResolverArquivoDoDonoAsync(_cenario.ProcessoId, arquivoDoDono.Id, CancellationToken.None);
        resultado.Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        await _cenario.Documentos.DidNotReceiveWithAnyArgs().ObterArquivoAsync(default, default);
    }

    [Fact]
    public async Task ResolverArquivoDoDonoAsync_DonoDeInscricaoCancelada_DevolveArquivo()
    {
        Inscricao inscricao = InscricaoEnviadaDeTeste.Enviar(_cenario.Rascunho());
        inscricao.Cancelar(null, "titular", DateTimeOffset.UnixEpoch, PrecondicaoIfMatch.DeTags([inscricao.ETag])).IsSuccess.Should().BeTrue();
        ArquivoDaApresentacao arquivo = _cenario.ArquivoPendente(inscricao);
        _cenario.Inscricoes.ExisteArquivoDoDonoAsync(arquivo.Id, _cenario.ProcessoId, _cenario.Dono, "conta-1", Arg.Any<CancellationToken>()).Returns(true);
        Result<ArquivoDaApresentacao> resultado = await _cenario.Acesso().ResolverArquivoDoDonoAsync(_cenario.ProcessoId, arquivo.Id, CancellationToken.None);
        resultado.Value.Should().BeSameAs(arquivo);
    }
}
