namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ProtecaoDoCatalogo;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport.CatalogoDeProtecaoDeTeste;

/// <summary>O histórico da proteção de um item, lido por quem mantém o cadastro dele (ADR-0153).</summary>
public sealed class ListarAtosDoItemDaProtecaoQueryHandlerTests
{
    private readonly ITipoDocumentoRepository _tipos = Substitute.For<ITipoDocumentoRepository>();
    private readonly IDadoCandidatoRepository _dados = Substitute.For<IDadoCandidatoRepository>();
    private readonly IAtoDaProtecaoDoCatalogoRepository _atos = Substitute.For<IAtoDaProtecaoDoCatalogoRepository>();

    private Task<Result<IReadOnlyList<AtoDaProtecaoDto>>> ListarAsync(CadastroDaProtecaoDoCatalogo cadastro, Guid id) =>
        ListarAtosDoItemDaProtecaoQueryHandler.Handle(
            new ListarAtosDoItemDaProtecaoQuery(cadastro, id), _tipos, _dados, _atos, CancellationToken.None);

    [Fact(DisplayName = "O dado lê só os atos do próprio cadastro")]
    public async Task Dado_LeOsAtosDoDado()
    {
        DadoCandidato dado = NovoDado();
        _dados.ObterPorIdParaLeituraAsync(dado.Id, Arg.Any<CancellationToken>()).Returns(dado);
        _atos.ListarDoItemAsync(CadastroDoCatalogo.Dado, dado.Id, Arg.Any<CancellationToken>()).Returns(
        [
            AtoDaProtecaoDoCatalogo.Registrar(Retrato(dado), AtoDaProtecao.Solicitacao, new AtorDoAto(Emissor, Isabella, "Isabella Priscila Figueiredo"), Agora),
        ]);

        Result<IReadOnlyList<AtoDaProtecaoDto>> resultado = await ListarAsync(CadastroDaProtecaoDoCatalogo.Dado, dado.Id);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().ContainSingle().Which.Ato.Should().Be("SOLICITACAO");
        await _tipos.DidNotReceive().ObterPorIdParaLeituraAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O dado que não existe recusa com o erro de dado do candidato não encontrado, sem ler o registro")]
    public async Task DadoInexistente_RecusaComDadoDoCandidatoNaoEncontrado()
    {
        Result<IReadOnlyList<AtoDaProtecaoDto>> resultado = await ListarAsync(CadastroDaProtecaoDoCatalogo.Dado, Guid.NewGuid());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(DadoCandidatoErrorCodes.NaoEncontrado);
        await _atos.DidNotReceiveWithAnyArgs().ListarDoItemAsync(default, default, default);
    }

    [Fact(DisplayName = "O tipo de documento que não existe recusa com o erro de tipo de documento não encontrado, sem ler o registro")]
    public async Task TipoInexistente_RecusaComTipoDeDocumentoNaoEncontrado()
    {
        Result<IReadOnlyList<AtoDaProtecaoDto>> resultado = await ListarAsync(CadastroDaProtecaoDoCatalogo.TipoDocumento, Guid.NewGuid());

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(TipoDocumentoErrorCodes.NaoEncontrado);
        await _atos.DidNotReceiveWithAnyArgs().ListarDoItemAsync(default, default, default);
    }
}
