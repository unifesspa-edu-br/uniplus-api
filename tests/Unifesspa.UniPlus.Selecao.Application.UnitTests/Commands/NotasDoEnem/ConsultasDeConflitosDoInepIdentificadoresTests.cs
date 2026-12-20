namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConsultasDeConflitosDoInepIdentificadoresTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new(semFormularioDeInscricao: true, "2025");
    private readonly ILeitorDosConflitosDoRetornoDoInep _leitor = Substitute.For<ILeitorDosConflitosDoRetornoDoInep>();
    private readonly ILoteDeNotasDoEnemRepository _lotes = Substitute.For<ILoteDeNotasDoEnemRepository>();
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();

    [Fact]
    public async Task Listar_ComPermissao_BuscaInscricoesDistintasERegistraAcesso()
    {
        Guid inscricao = Guid.NewGuid();
        PrepararConflitos(inscricao);
        _lotes.ObterInscritosAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, InscritoDoLote>
        { [inscricao] = new("123", "Pessoa Inventada", "***.123.456-**", Guid.NewGuid(), null, null) });
        _verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoPermitida(null!, null!, null!));
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync();
        resultado.Should().OnlyContain(c => c.Candidato.Nome == "Pessoa Inventada" && c.Candidato.CpfMascarado == "***.123.456-**");
        await _lotes.Received(1).ObterInscritosAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(inscricao)), Arg.Any<CancellationToken>());
        await _verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 1 && ids.Contains(inscricao)), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_SemPermissao_NaoBuscaNemRegistraIdentificadores()
    {
        PrepararConflitos(Guid.NewGuid());
        _verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoNegada(null!, null!, null!));
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync();
        string json = JsonSerializer.Serialize(resultado, JsonSerializerOptions.Web);
        json.Should().NotContain("\"nome\"").And.NotContain("\"cpfMascarado\"");
        json.Should().Contain("\"inscricaoId\"").And.Contain("\"numeroDeInscricao\"");
        await _lotes.DidNotReceiveWithAnyArgs().ObterInscritosAsync(default!, default);
        await _verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    private void PrepararConflitos(Guid inscricao)
    {
        ConflitoDoRetornoDoInep conflito = new(Guid.NewGuid(), Guid.NewGuid(), new(inscricao, "123", Guid.NewGuid(), null, null), true, [], [], []);
        _leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(new[] { conflito, conflito with { OcorrenciaId = Guid.NewGuid() } });
    }

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInepDto>> ConsultarAsync()
    {
        ListarConflitosDoRetornoDoInepQuery query = new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.VersaoId);
        ContextoDaVersaoFixadaResolver contexto = new(Substitute.For<IProcessoSeletivoRepository>(), null!);
        ConsultaDosConflitosDoInep consulta = new(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _leitor, _verificador, _lotes, contexto, TimeProvider.System);
        return (await ListarConflitosDoRetornoDoInepQueryHandler.Handle(query, consulta, CancellationToken.None)).Value!;
    }
}
