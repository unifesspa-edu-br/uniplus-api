namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;
using NSubstitute.Core;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services.ExportacaoDaVersaoPublicada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;

public sealed class ExportarVersaoPublicadaQueryHandlerTests
{
    private const string MensagemDaRecusa = "A versão publicada não pôde ser lida. Nada foi gravado; avise a equipe de suporte.";
    private static readonly DateTimeOffset Agora = new(2026, 3, 13, 19, 0, 0, TimeSpan.Zero);
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly IProcessoSeletivoRepository _repositorio = Substitute.For<IProcessoSeletivoRepository>();
    private readonly IRegistroCodecsEnvelope _registro = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly ILogger<ExportarVersaoPublicadaQuery> _logger = Substitute.For<ILogger<ExportarVersaoPublicadaQuery>>();
    private readonly IProjecaoDaVersaoPublicada _projecao = Substitute.For<IProjecaoDaVersaoPublicada>();

    [Fact]
    public async Task Handle_VersaoVigente_UsaRelogioEProjetaDocumento()
    {
        VersaoConfiguracao versao = NovaVersao();
        AceitarLeitura();
        _repositorio.ObterVersaoVigenteAsync(_processoId, Agora, Arg.Any<CancellationToken>()).Returns(versao);
        _projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(new JsonObject { ["teste"] = true }));
        Result<VersaoPublicadaExportadaDto> resultado = await ConsultarAsync(null);
        resultado.Value!.ETag.Should().Be($"\"{versao.HashConfiguracao}\"");
        resultado.Value.Documento["teste"]!.GetValue<bool>().Should().BeTrue();
        _projecao.Received(1).Projetar(Arg.Is<VersaoPublicada>(v => v.ProcessoSeletivoId == _processoId && v.Numero == 1 && v.PublicadaEm == Agora && v.Conteudo == versao.ConfiguracaoCongelada));
    }

    [Fact]
    public async Task Handle_NumeroInformado_ConsultaVersaoSolicitada()
    {
        AceitarLeitura();
        _repositorio.ObterVersaoPorNumeroAsync(_processoId, 1, Arg.Any<CancellationToken>()).Returns(NovaVersao());
        _projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Success(new JsonObject()));
        Result<VersaoPublicadaExportadaDto> resultado = await ConsultarAsync(1);
        resultado.IsSuccess.Should().BeTrue();
        await _repositorio.DidNotReceive().ObterVersaoVigenteAsync(Arg.Any<Guid>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(2, true, "ProcessoSeletivo.VersaoNaoEncontrada")]
    [InlineData(2, false, "ProcessoSeletivo.NaoEncontrado")]
    [InlineData(null, true, "Snapshot.VigenteAusente")]
    [InlineData(null, false, "ProcessoSeletivo.NaoEncontrado")]
    public async Task Handle_SemVersao_RetornaErroCorrespondente(int? numero, bool existe, string codigo)
    {
        _repositorio.ExisteAsync(_processoId, Arg.Any<CancellationToken>()).Returns(existe);
        Result<VersaoPublicadaExportadaDto> resultado = await ConsultarAsync(numero);
        resultado.Error!.Code.Should().Be(codigo);
        _projecao.DidNotReceive().Projetar(Arg.Any<VersaoPublicada>());
    }

    [Fact]
    public async Task Handle_RegistroRecusa_DevolveErroSemCampoENaoProjeta()
    {
        VersaoConfiguracao versao = NovaVersao();
        DomainError erro = new("EnvelopeCodec.EnvelopeMalformado", "O caminho cronogramaFases.fases[0] está inválido.");
        _repositorio.ObterVersaoPorNumeroAsync(_processoId, 1, Arg.Any<CancellationToken>()).Returns(versao);
        _registro.Reidratar(versao).Returns(Result<EnvelopeReidratado>.ValidationFailure([new("caminho", erro)]));
        Result<VersaoPublicadaExportadaDto> resultado = await ConsultarAsync(1);
        resultado.Error!.Code.Should().Be(erro.Code);
        resultado.Error!.Message.Should().Be(MensagemDaRecusa);
        resultado.Errors.Should().ContainSingle().Which.Field.Should().BeNull();
        _projecao.DidNotReceive().Projetar(Arg.Any<VersaoPublicada>());
    }

    [Fact]
    public async Task Handle_RegistroRecusa_RegistraAvisoSemMensagemOriginal()
    {
        const string mensagem = "CONTEUDO_FICTICIO_DO_REGISTRO";
        VersaoConfiguracao versao = NovaVersao();
        _logger.IsEnabled(LogLevel.Warning).Returns(true);
        _repositorio.ObterVersaoPorNumeroAsync(_processoId, 1, Arg.Any<CancellationToken>()).Returns(versao);
        _registro.Reidratar(versao).Returns(Result<EnvelopeReidratado>.ValidationFailure([new("CAMPO_FICTICIO", new DomainError(ErrosCodecEnvelope.EnvelopeMalformado, mensagem))]));
        await ConsultarAsync(1);
        ICall chamada = _logger.ReceivedCalls().Single(item => item.GetMethodInfo().Name == nameof(ILogger.Log));
        chamada.GetArguments()[0].Should().Be(LogLevel.Warning);
        IReadOnlyList<KeyValuePair<string, object?>> dados = (IReadOnlyList<KeyValuePair<string, object?>>)chamada.GetArguments()[2]!;
        ConferirDadosDaRecusa(dados, versao);
        chamada.GetArguments()[2]!.ToString().Should().NotContain(mensagem).And.NotContain("CAMPO_FICTICIO");
        dados.Should().NotContain(item => item.Value != null && item.Value.ToString()!.Contains(mensagem, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Handle_ProjecaoFalhaDepoisDaLeitura_PropagaExcecao()
    {
        AceitarLeitura();
        _repositorio.ObterVersaoPorNumeroAsync(_processoId, 1, Arg.Any<CancellationToken>()).Returns(NovaVersao());
        _projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(_ => throw new InvalidOperationException("defeito"));
        Func<Task> acao = async () => await ConsultarAsync(1);
        await acao.Should().ThrowAsync<InvalidOperationException>().WithMessage("defeito");
    }

    [Fact]
    public async Task Handle_ProjecaoRecusa_DevolveARecusaDaProjecao()
    {
        AceitarLeitura();
        DomainError erro = new(ErrosCodecEnvelope.EnvelopeMalformado, MensagemDaRecusa);
        _repositorio.ObterVersaoPorNumeroAsync(_processoId, 1, Arg.Any<CancellationToken>()).Returns(NovaVersao());
        _projecao.Projetar(Arg.Any<VersaoPublicada>()).Returns(Result<JsonObject>.Failure(erro));
        Result<VersaoPublicadaExportadaDto> resultado = await ConsultarAsync(1);
        resultado.Error.Should().Be(erro);
    }

    [Fact]
    public void DaVersaoLida_RegistroRecusa_DevolveFalha()
    {
        DomainError erro = new("EnvelopeCodec.EnvelopeMalformado", "Conteúdo ilegível.");
        Result<VersaoPublicada> resultado = LeituraDaVersaoPublicada.DaVersaoLida(NovaVersao(), Result<EnvelopeReidratado>.Failure(erro), NullLogger.Instance);
        resultado.Error!.Message.Should().Be(MensagemDaRecusa);
        resultado.Value.Should().BeNull();
    }

    private void ConferirDadosDaRecusa(IReadOnlyList<KeyValuePair<string, object?>> dados, VersaoConfiguracao versao)
    {
        dados.Should().Contain(item => item.Key == "Processo" && Equals(item.Value, _processoId));
        dados.Should().Contain(item => item.Key == "Versao" && Equals(item.Value, versao.NumeroVersao));
        dados.Should().Contain(item => item.Key == "Codigo" && Equals(item.Value, ErrosCodecEnvelope.EnvelopeMalformado));
        dados.Should().Contain(item => item.Key == "Referencia" && Equals(item.Value, "desconhecida"));
        dados.Should().Contain(item => item.Key == "Caminho" && Equals(item.Value, "desconhecido"));
    }

    private void AceitarLeitura() =>
        _registro.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(Result<EnvelopeReidratado>.Success(null!));

    private Task<Result<VersaoPublicadaExportadaDto>> ConsultarAsync(int? numero) =>
        ExportarVersaoPublicadaQueryHandler.Handle(new(_processoId, numero), _repositorio, _projecao, _registro, new RelogioFixo(), _logger, CancellationToken.None);

    private VersaoConfiguracao NovaVersao() => VersaoConfiguracao.Abrir(
        _processoId, new DocumentoCongelado(Encoding.UTF8.GetBytes("{}"), "1.0", "canonical-json/sha256@v1", new string('a', 64)),
        Guid.CreateVersion7(), "conta-teste", Agora);

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
