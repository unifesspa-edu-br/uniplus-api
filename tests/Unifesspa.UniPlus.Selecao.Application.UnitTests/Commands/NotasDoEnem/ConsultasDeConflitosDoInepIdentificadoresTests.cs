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
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class ConsultasDeConflitosDoInepIdentificadoresTests
{
    private readonly CenarioDaConsultaDosConflitos _cenario = new();

    [Fact]
    public async Task Listar_ComPermissao_BuscaInscricoesDistintasERegistraAcesso()
    {
        Guid inscricao = Guid.NewGuid();
        PrepararConflitos(inscricao);
        _cenario.Lotes.ObterIdentificacoesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, IdentificacaoDoInscrito>
        { [inscricao] = new("Pessoa Inventada", "***.123.456-**") });
        _cenario.ComPermissoes(consultar: true, verIdentificadores: true);
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync();
        resultado.Should().OnlyContain(c => c.Candidato.Nome == "Pessoa Inventada" && c.Candidato.CpfMascarado == "***.123.456-**");
        await _cenario.Lotes.DidNotReceiveWithAnyArgs().ObterInscritosAsync(default!, default);
        await _cenario.Lotes.Received(1).ObterIdentificacoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 1 && ids.Contains(inscricao)), Arg.Any<CancellationToken>());
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 1 && ids.Contains(inscricao)), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_SemIdentificadores_OmiteNomeECpfERegistraCadaInscricao()
    {
        Guid inscricao = Guid.NewGuid();
        PrepararConflitos(inscricao);
        IReadOnlyList<ConflitoDoRetornoDoInepDto> resultado = await ConsultarAsync();
        string json = JsonSerializer.Serialize(resultado, JsonSerializerOptions.Web);
        json.Should().NotContain("\"nome\"").And.NotContain("\"cpfMascarado\"");
        json.Should().Contain("\"inscricaoId\"").And.Contain("\"numeroDeInscricao\"");
        await _cenario.Lotes.DidNotReceiveWithAnyArgs().ObterIdentificacoesAsync(default!, default);
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 1 && ids.Contains(inscricao)), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_ConsultaNegada_RecusaSemLerConflitosERegistraANegativa()
    {
        PrepararConflitos(Guid.NewGuid());
        _cenario.ComPermissoes(consultar: false, verIdentificadores: false);
        Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>> resultado = await ResponderAsync();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await _cenario.Leitor.DidNotReceiveWithAnyArgs().ListarAsync(default, default, default!, default);
        await _cenario.Verificador.Received(1).RegistrarDesfechoAsync(
            Arg.Is<IReadOnlyCollection<DecisaoDeAcesso>>(d => d.Single() is DecisaoNegada), IntencaoDoRegistro.Pedido, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Listar_RegistroNaoGravado_NaoEntregaConflitos()
    {
        PrepararConflitos(Guid.NewGuid());
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(_ => Task.FromException(new InvalidOperationException("Falha no registro.")));
        Func<Task> consulta = async () => await ResponderAsync();
        await consulta.Should().ThrowAsync<InvalidOperationException>().WithMessage("Falha no registro.");
    }

    [Fact]
    public async Task Listar_ComPermissaoESemNome_MantemCpfMascarado()
    {
        Guid inscricao = Guid.NewGuid();
        PrepararConflitos(inscricao);
        _cenario.Lotes.ObterIdentificacoesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, IdentificacaoDoInscrito>
        { [inscricao] = new(null, "***.123.456-**") });
        _cenario.ComPermissoes(consultar: true, verIdentificadores: true);
        string json = JsonSerializer.Serialize(await ConsultarAsync(), JsonSerializerOptions.Web);
        json.Should().NotContain("\"nome\"").And.Contain("\"cpfMascarado\"");
        await _cenario.Lotes.Received(1).ObterIdentificacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
    }

    private void PrepararConflitos(Guid inscricao)
    {
        ConflitoDoRetornoDoInep conflito = CenarioDaConsultaDosConflitos.CriarConflito(inscricao, Guid.NewGuid());
        _cenario.Leitor.ListarAsync(default, default, default!, default).ReturnsForAnyArgs(new[] { conflito, conflito with { OcorrenciaId = Guid.NewGuid() } });
    }

    private async Task<IReadOnlyList<ConflitoDoRetornoDoInepDto>> ConsultarAsync()
    {
        return (await ResponderAsync()).Value!;
    }

    private Task<Result<IReadOnlyList<ConflitoDoRetornoDoInepDto>>> ResponderAsync() =>
        ListarConflitosDoRetornoDoInepQueryHandler.Handle(_cenario.Query("2025"), _cenario.Consulta(), CancellationToken.None);
}
