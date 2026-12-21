namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using System.Collections.Concurrent;
using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class JustificativasNaConsultaDosConflitosTests
{
    private readonly CenarioDaConsultaDosConflitos _cenario = new();

    [Fact]
    public async Task Listar_ComPermissao_DecifraCadaDecisaoERegistraUmaVezPorInscricao()
    {
        ConflitoDoRetornoDoInep conflito = PrepararConflito();
        _cenario.Verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoPermitida(null!, null!, null!));
        _cenario.Cifrador.DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), default)
            .ReturnsForAnyArgs(c => TextoSensivel.Criar(c.Arg<TextoSensivelCifrado>().ParaBytes()[0] == 1 ? "Primeira escolha" : "Segunda escolha"));
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync();
        resultado.Single().Cursos.Single(c => c.Oferta.Id == conflito.Decisoes[0].OfertaCursoId).DecisaoVigente!.Justificativa.Should().Be("Primeira escolha");
        resultado.Single().Cursos.Single(c => c.Oferta.Id == conflito.Decisoes[1].OfertaCursoId).DecisaoVigente!.Justificativa.Should().Be("Segunda escolha");
        await _cenario.Cifrador.Received(2).DecifrarAsync(Arg.Any<TextoSensivelCifrado>(), Arg.Any<CancellationToken>());
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 1 && ids.Contains(conflito.Inscricao.Id)), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_SemPermissao_NaoDecifraEOmiteJustificativa()
    {
        PrepararConflito();
        _cenario.Verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoNegada(null!, null!, null!));
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync();
        resultado.Single().Cursos.Should().OnlyContain(c => c.DecisaoVigente != null && c.DecisaoVigente.Justificativa == null);
        JsonSerializer.Serialize(resultado, JsonSerializerOptions.Web).Should().NotContain("justificativa");
        await _cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
    }

    [Fact]
    public async Task Listar_ComFalhaNaDecifragem_PropagaAFalhaESemRespostaParcial()
    {
        PrepararConflito();
        _cenario.Verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoPermitida(null!, null!, null!));
        _cenario.Cifrador.DecifrarAsync(default!, default).ReturnsForAnyArgs(Task.FromException<TextoSensivel>(new InvalidOperationException("Falha fictícia")));
        Func<Task> consulta = async () => await ConsultarAsync();
        await consulta.Should().ThrowAsync<InvalidOperationException>().WithMessage("Falha fictícia");
    }

    [Fact]
    public async Task Listar_ComPermissao_SoDecifraDepoisDoRegistroDeAcesso()
    {
        ConflitoDoRetornoDoInep conflito = PrepararConflito();
        _cenario.Verificador.AvaliarAsync(default!, default!, default).ReturnsForAnyArgs(new DecisaoPermitida(null!, null!, null!));
        var registro = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var registroConcluidoEmCadaDecifragem = new ConcurrentQueue<bool>();
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(registro.Task);
        _cenario.Cifrador.DecifrarAsync(default!, default).ReturnsForAnyArgs(_ => RegistrarDecifragem(registro, registroConcluidoEmCadaDecifragem));
        Task<IReadOnlyList<ConflitoDoRetornoDoInepDto>> consulta = ConsultarAsync();
        _ = _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<Guid>>(), true, Arg.Any<CancellationToken>());
        consulta.IsCompleted.Should().BeFalse();
        await _cenario.Cifrador.DidNotReceiveWithAnyArgs().DecifrarAsync(default!, default);
        registro.SetResult();
        await consulta;
        registroConcluidoEmCadaDecifragem.Should().HaveCount(conflito.Decisoes.Count).And.OnlyContain(concluido => concluido);
    }

    private static TextoSensivel RegistrarDecifragem(TaskCompletionSource registro, ConcurrentQueue<bool> registroConcluidoEmCadaDecifragem)
    {
        registroConcluidoEmCadaDecifragem.Enqueue(registro.Task.IsCompleted);
        return TextoSensivel.Criar("Escolha fictícia");
    }

    private ConflitoDoRetornoDoInep PrepararConflito()
    {
        Guid primeira = Guid.NewGuid(), segunda = Guid.NewGuid();
        ConflitoDoRetornoDoInep conflito = CenarioDaConsultaDosConflitos.CriarConflito(Guid.NewGuid(), Guid.NewGuid(), primeira, segunda);
        conflito = conflito with { Decisoes = [Decisao(primeira, 1), Decisao(segunda, 2)] };
        _cenario.Leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(new[] { conflito });
        return conflito;
    }

    private static DecisaoVigenteDoConflito Decisao(Guid oferta, byte cifra) =>
        new(Guid.NewGuid(), oferta, Guid.NewGuid(), 1, null, DateTimeOffset.UnixEpoch, TextoSensivelCifrado.Reidratar([cifra]));

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInepDto>> ConsultarAsync() =>
        (await ListarConflitosDoRetornoDoInepQueryHandler.Handle(_cenario.Query("2025"), _cenario.Consulta(), CancellationToken.None)).Value!;
}
