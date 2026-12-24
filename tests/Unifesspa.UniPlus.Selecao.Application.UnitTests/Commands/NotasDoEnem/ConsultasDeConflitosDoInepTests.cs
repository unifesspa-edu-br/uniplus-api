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
    private readonly CenarioDaConsultaDosConflitos _cenario = new();

    [Fact]
    public async Task Listar_SemConflitos_DevolveListaVazia()
    {
        ListarConflitosDoRetornoDoInepQuery query = _cenario.Query("2025");
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ListarConflitosDoRetornoDoInepQueryHandler.Handle(query,
            _cenario.Consulta(), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_EdicaoNaoAdmitida_PropagaErroSemLerConflitos()
    {
        ListarConflitosDoRetornoDoInepQuery query = _cenario.Query("2024");
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ListarConflitosDoRetornoDoInepQueryHandler.Handle(query,
            _cenario.Consulta(), CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EdicaoNaoAdmitida);
        await _cenario.Leitor.DidNotReceiveWithAnyArgs().ListarAsync(default, default, default!, default);
    }

    [Fact]
    public async Task Obter_EdicaoNaoAdmitida_PropagaErroSemLerConflito()
    {
        ObterConflitoDoRetornoDoInepQuery query = new(_cenario.Enem.ProcessoId, _cenario.Enem.EtapaDoEnem.Id, "2024", _cenario.Enem.VersaoId, Guid.NewGuid());
        Result<ConflitoDoRetornoDoInepDto> resultado = await ObterConflitoDoRetornoDoInepQueryHandler.Handle(query,
            _cenario.Consulta(), CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EdicaoNaoAdmitida);
        await _cenario.Leitor.DidNotReceiveWithAnyArgs().ObterAsync(default, default, default!, default, default);
    }

    [Fact]
    public async Task Obter_NaoEncontradoNoEscopo_DevolveErro()
    {
        ObterConflitoDoRetornoDoInepQuery query = new(_cenario.Enem.ProcessoId, _cenario.Enem.EtapaDoEnem.Id, "2025", _cenario.Enem.VersaoId, Guid.NewGuid());
        Result<ConflitoDoRetornoDoInepDto> resultado = await ObterConflitoDoRetornoDoInepQueryHandler.Handle(query,
            _cenario.Consulta(), CancellationToken.None);
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ConflitoNaoEncontrado);
        await _cenario.Leitor.Received(1).ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId, query.Edicao, query.OcorrenciaId, Arg.Any<CancellationToken>());
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_PermissaoDeIdentificadores_ProjetaMascara(bool mascara)
    {
        LinhaDoConflito linha = new(Guid.NewGuid(), 1, "111111111111", [], []);
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), null, Guid.NewGuid(), null, null), true, [], [linha], []);
        _cenario.Leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(new[] { conflito });
        _cenario.ComPermissoes(consultar: true, verIdentificadores: mascara);
        ListarConflitosDoRetornoDoInepQuery query = _cenario.Query("2025");
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ListarConflitosDoRetornoDoInepQueryHandler.Handle(query,
            _cenario.Consulta(), CancellationToken.None);
        string json = JsonSerializer.Serialize(resultado.Value);
        resultado.Value![0].Linhas[0].NumeroDeInscricaoNoEnemMascarado.Should().Be(mascara ? "•••••••" : null);
        json.Should().NotContain("111111111111");
        if (!mascara) json.Should().NotContain("NumeroDeInscricaoNoEnemMascarado");
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(),
            Arg.Any<string>(), Arg.Is<IReadOnlyList<Guid>>(ids => ids.Contains(conflito.Inscricao.Id)), true, Arg.Any<CancellationToken>());
    }
}
