namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// O arquivo da fase só serve ao ato dela; o da unidade dona serve ao ato avulso e, no ato da fase, só a quem publica o
/// processo na unidade dona.
/// </summary>
public sealed class DocumentosUtilizaveisNoAtoTests
{
    private static readonly PermissionRequirement PublicarNaDona = PermissaoSelecao.ProcessosPublicar.Requisito;

    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly IUnidadeDonaDoProcesso _donos = Substitute.For<IUnidadeDonaDoProcesso>();
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly Guid _unidadeDona = Guid.CreateVersion7();
    private readonly Guid _faseId = Guid.CreateVersion7();
    private readonly DocumentoAPublicar _daDona;
    private readonly DocumentoAPublicar _daFase;
    private readonly DocumentoAPublicar _deOutraFase;

    public DocumentosUtilizaveisNoAtoTests()
    {
        _donos.DoProcessoAsync(_processoId, Arg.Any<CancellationToken>()).Returns(_unidadeDona);
        _daDona = DocumentoAPublicar.IniciarPendente(
            _processoId, FinalidadeDoDocumento.DocumentoDeAto, "aviso", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        _daFase = DaFase(_faseId);
        _deOutraFase = DaFase(Guid.CreateVersion7());
    }

    [Fact(DisplayName = "No ato avulso, só serve o arquivo da unidade dona, sem decidir permissão alguma")]
    public async Task AtoAvulso_SoOsDaDona()
    {
        IReadOnlyList<DocumentoAPublicar> utilizaveis = await SelecionarAsync(null, _daDona, _daFase, _deOutraFase);

        utilizaveis.Should().Equal(_daDona);
        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    [Fact(DisplayName = "No ato da fase, o arquivo dela serve e o de outra fase não, sem consultar a permissão na unidade dona")]
    public async Task AtoDaFase_SemArquivoDaDona_NaoConsultaAPermissao()
    {
        IReadOnlyList<DocumentoAPublicar> utilizaveis = await SelecionarAsync(_faseId, _daFase, _deOutraFase);

        utilizaveis.Should().Equal(_daFase);
        await _donos.DidNotReceiveWithAnyArgs().DoProcessoAsync(default, default);
        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
        await _verificador.DidNotReceiveWithAnyArgs().PodeAsync(default!, default, default);
    }

    [Fact(DisplayName = "No ato da fase, o arquivo da unidade dona serve a quem publica o processo nela, com a decisão tomada uma vez")]
    public async Task AtoDaFase_ComPermissaoNaDona_AceitaOArquivoDela()
    {
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);

        IReadOnlyList<DocumentoAPublicar> utilizaveis = await SelecionarAsync(_faseId, _daDona, _daFase, _deOutraFase);

        utilizaveis.Should().Equal(_daDona, _daFase);
        await _verificador.Received(1).ExigirAsync(
            PublicarNaDona,
            Arg.Is<ResourceContext?>(r => r!.UnidadeProprietariaId == _unidadeDona && r.ProcessoId == _processoId),
            Arg.Any<CancellationToken>());
    }

    [Theory(DisplayName = "No ato da fase, o arquivo da unidade dona não serve a quem não recebeu a permissão nela")]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta)]
    [InlineData(ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente)]
    public async Task AtoDaFase_SemPermissaoNaDona_NaoAceitaOArquivoDela(ResultadoDoAcesso acesso)
    {
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(acesso);

        IReadOnlyList<DocumentoAPublicar> utilizaveis = await SelecionarAsync(_faseId, _daDona, _daFase);

        utilizaveis.Should().Equal(_daFase);
    }

    [Fact(DisplayName = "A falha ao registrar a negativa na unidade dona segue para quem responde a indisponibilidade")]
    public async Task RegistroIndisponivel_Propaga()
    {
        _verificador.ExigirAsync(default!, default, default)
            .ReturnsForAnyArgs<ResultadoDoAcesso>(_ => throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro indisponível")));

        Func<Task> selecao = () => SelecionarAsync(_faseId, _daDona);

        await selecao.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    private DocumentoAPublicar DaFase(Guid faseId) => DocumentoAPublicar.IniciarPendenteDaFase(
        _processoId, faseId, "resultado", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;

    private Task<IReadOnlyList<DocumentoAPublicar>> SelecionarAsync(Guid? faseDoAto, params DocumentoAPublicar[] documentos) =>
        new DocumentosUtilizaveisNoAto(_verificador, _donos).SelecionarAsync(_processoId, faseDoAto, documentos, CancellationToken.None);
}
