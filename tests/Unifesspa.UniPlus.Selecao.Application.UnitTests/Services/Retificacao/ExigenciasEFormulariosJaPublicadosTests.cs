namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services.Retificacao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

public sealed class ExigenciasEFormulariosJaPublicadosTests
{
    [Fact]
    public async Task LerAsync_VersoesForaDeOrdem_LeUmaVezEReidrataEmOrdemCrescente()
    {
        VersaoConfiguracao primeira = Versao();
        VersaoConfiguracao segunda = VersaoConfiguracao.Suceder(primeira, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(primeira.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([segunda, primeira]);
        IRegistroCodecsEnvelope codecs = CodecsDeTeste.QueReidrataSemTiposDeAto();
        ExigenciasEFormulariosJaPublicados servico = new(repositorio, codecs);
        Result<PartesJaPublicadasLidas> resultado = await servico.LerAsync(primeira.ProcessoSeletivoId, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await repositorio.Received(1).ObterVersoesAsync(primeira.ProcessoSeletivoId, CancellationToken.None);
        Received.InOrder(() => { codecs.Reidratar(primeira); codecs.Reidratar(segunda); });
    }

    [Fact]
    public async Task LerAsync_FalhaNaReidratacao_DevolveFalha()
    {
        VersaoConfiguracao versao = Versao();
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(versao.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([versao]);
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        DomainError erro = new("Envelope.Invalido", "Envelope inválido.");
        codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Failure(erro));
        Result<PartesJaPublicadasLidas> resultado = await new ExigenciasEFormulariosJaPublicados(repositorio, codecs).LerAsync(versao.ProcessoSeletivoId, CancellationToken.None);
        resultado.Error.Should().Be(erro);
    }

    [Fact]
    public async Task LerAsync_FormularioPresenteEmDuasVersoes_UltimaVersaoVenceMesmoQuandoAusenteNaTerceira()
    {
        VersaoConfiguracao primeira = Versao();
        VersaoConfiguracao segunda = VersaoConfiguracao.Suceder(primeira, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        VersaoConfiguracao terceira = VersaoConfiguracao.Suceder(segunda, Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterVersoesAsync(primeira.ProcessoSeletivoId, Arg.Any<CancellationToken>()).Returns([terceira, primeira, segunda]);
        IRegistroCodecsEnvelope codecs = Substitute.For<IRegistroCodecsEnvelope>();
        FormularioProcesso formulario = new MontagemDeProjecaoDoFormulario.Cenario().Inscricao;
        EnvelopeReidratado original = CodecsDeTeste.QueReidrataSemTiposDeAto().Reidratar(primeira).Value!;
        codecs.Reidratar(primeira).Returns(Result<EnvelopeReidratado>.Success(ComFormularios(original, [formulario])));
        codecs.Reidratar(segunda).Returns(Result<EnvelopeReidratado>.Success(ComFormularios(original, [formulario])));
        codecs.Reidratar(terceira).Returns(Result<EnvelopeReidratado>.Success(ComFormularios(original, [])));
        Result<PartesJaPublicadasLidas> resultado = await new ExigenciasEFormulariosJaPublicados(repositorio, codecs).LerAsync(primeira.ProcessoSeletivoId, CancellationToken.None);
        resultado.Value!.UltimaVersaoDosFormularios[formulario.Codigo.Valor].Should().BeSameAs(segunda);
    }

    private static EnvelopeReidratado ComFormularios(EnvelopeReidratado envelope, IReadOnlyList<FormularioProcesso> formularios)
    {
        ConfiguracaoPublicada original = envelope.Configuracao;
        ConfiguracaoPublicada configuracao = new(original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias,
            new ColetaDeclarada([], [], formularios, [], [], [], null), original.DivulgacaoETaxa, original.IdentificadorLegivel);
        return new(configuracao, envelope.Dados, envelope.HashDocumento, envelope.FusoHorario, envelope.Retificacao, envelope.Conformidade, envelope.DadosDeCatalogo);
    }

    private static DocumentoCongelado Congelado() => new([1], "0.0.57", "canonical-json/sha256@v1", new string('a', 64));
    private static VersaoConfiguracao Versao() => VersaoConfiguracao.Abrir(Guid.NewGuid(), Congelado(), Guid.NewGuid(), "sub", DateTimeOffset.UnixEpoch);
}
