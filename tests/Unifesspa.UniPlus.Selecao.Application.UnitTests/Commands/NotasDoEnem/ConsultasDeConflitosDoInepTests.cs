namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConsultasDeConflitosDoInepTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new(semFormularioDeInscricao: true, "2025");
    private readonly ILeitorDosConflitosDoRetornoDoInep _leitor = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();

    [Fact]
    public async Task Listar_SemConflitos_DevolveListaVazia()
    {
        ListarConflitosDoRetornoDoInepQuery query = new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.VersaoId);
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ListarConflitosDoRetornoDoInepQueryHandler.Handle(query,
            new ConsultaDosConflitosDoInep(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor, _verificador, Substitute.For<ILoteDeNotasDoEnemRepository>(), new ContextoDaVersaoFixadaResolver(Substitute.For<IProcessoSeletivoRepository>(), null!), TimeProvider.System), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_EdicaoNaoAdmitida_PropagaErroSemLerConflitos()
    {
        ListarConflitosDoRetornoDoInepQuery query = new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2024", _cenario.VersaoId);
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ListarConflitosDoRetornoDoInepQueryHandler.Handle(query,
            new ConsultaDosConflitosDoInep(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor, _verificador, Substitute.For<ILoteDeNotasDoEnemRepository>(), new ContextoDaVersaoFixadaResolver(Substitute.For<IProcessoSeletivoRepository>(), null!), TimeProvider.System), CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EdicaoNaoAdmitida);
        await _leitor.DidNotReceiveWithAnyArgs().ListarAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Obter_EdicaoNaoAdmitida_PropagaErroSemLerConflito()
    {
        ObterConflitoDoRetornoDoInepQuery query = new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2024", _cenario.VersaoId, Guid.NewGuid());
        Result<ConflitoDoRetornoDoInepDto> resultado = await ObterConflitoDoRetornoDoInepQueryHandler.Handle(query,
            new ConsultaDosConflitosDoInep(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor, _verificador, Substitute.For<ILoteDeNotasDoEnemRepository>(), new ContextoDaVersaoFixadaResolver(Substitute.For<IProcessoSeletivoRepository>(), null!), TimeProvider.System), CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EdicaoNaoAdmitida);
        await _leitor.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default!, default, default);
    }

    [Fact]
    public async Task Obter_NaoEncontradoNoEscopo_DevolveErro()
    {
        ObterConflitoDoRetornoDoInepQuery query = new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.VersaoId, Guid.NewGuid());
        Result<ConflitoDoRetornoDoInepDto> resultado = await ObterConflitoDoRetornoDoInepQueryHandler.Handle(query,
            new ConsultaDosConflitosDoInep(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor, _verificador, Substitute.For<ILoteDeNotasDoEnemRepository>(), new ContextoDaVersaoFixadaResolver(Substitute.For<IProcessoSeletivoRepository>(), null!), TimeProvider.System), CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ConflitoNaoEncontrado);
        await _leitor.Received(1).ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.OcorrenciaId, Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData(ResultadoDoAcesso.Permitido, true)]
    [InlineData(ResultadoDoAcesso.Negado, false)]
    public async Task Listar_PermissaoDeIdentificadores_ProjetaMascara(ResultadoDoAcesso acesso, bool mascara)
    {
        LinhaDoConflito linha = new(Guid.NewGuid(), 1, "111111111111", [], []);
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [], [linha], []);
        _leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(new[] { conflito });
        _verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(acesso == ResultadoDoAcesso.Permitido
            ? new DecisaoPermitida(null!, null!, null!) : new DecisaoNegada(null!, null!, null!));
        ListarConflitosDoRetornoDoInepQuery query = new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.VersaoId);
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ListarConflitosDoRetornoDoInepQueryHandler.Handle(query,
            new ConsultaDosConflitosDoInep(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor, _verificador, Substitute.For<ILoteDeNotasDoEnemRepository>(), new ContextoDaVersaoFixadaResolver(Substitute.For<IProcessoSeletivoRepository>(), null!), TimeProvider.System), CancellationToken.None);
        string json = JsonSerializer.Serialize(resultado.Value);
        resultado.Value![0].Linhas[0].NumeroDeInscricaoNoEnemMascarado.Should().Be(mascara ? "•••••••" : null);
        json.Should().NotContain("111111111111");
        if (!mascara) json.Should().NotContain("NumeroDeInscricaoNoEnemMascarado");
        await ConferirRegistroAsync(mascara, conflito.Inscricao.Id);
    }
    private async Task ConferirRegistroAsync(bool mascara, Guid inscricaoId)
    {
        if (mascara)
            await _verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(),
                Arg.Any<string>(), Arg.Is<IReadOnlyList<Guid>>(ids => ids.Contains(inscricaoId)), true, Arg.Any<CancellationToken>());
        else
            await _verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }
}
