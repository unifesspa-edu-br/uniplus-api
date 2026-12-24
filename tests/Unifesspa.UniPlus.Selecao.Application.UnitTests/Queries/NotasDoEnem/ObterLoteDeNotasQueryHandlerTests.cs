namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.NotasDoEnem;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ObterLoteDeNotasQueryHandlerTests
{
    private readonly CenarioDaConsultaDosConflitos _cenario = new();
    private readonly Guid _inscricao = Guid.NewGuid();
    private readonly Guid _ausente = Guid.NewGuid();

    [Fact]
    public async Task Handle_SemIdentificadores_OcultaNomeECpfERegistraCadaInscricao()
    {
        PrepararLote();
        LoteDeNotasDoEnemDto resultado = (await ConsultarAsync()).Value!;
        resultado.Ocorrencias.Should().HaveCount(2).And.OnlyContain(o => o.NomeDoCandidato == null && o.CpfMascarado == null);
        resultado.Ausentes.Should().HaveCount(2).And.OnlyContain(a => a.NomeDoCandidato == null && a.CpfMascarado == null);
        await _cenario.Lotes.DidNotReceiveWithAnyArgs().ObterIdentificacoesAsync(default!, default);
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(),
            Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 2 && ids.Contains(_inscricao) && ids.Contains(_ausente)), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SemIdentificadores_RespostaSerializadaNaoExpoeIdentificadores()
    {
        PrepararLote();
        string json = JsonSerializer.Serialize((await ConsultarAsync()).Value!, JsonSerializerOptions.Web);
        json.Should().NotContain("Maria Teste Silva").And.NotContain("Pessoa Teste Arquivo").And.NotContain("***.123.456-**");
    }

    [Fact]
    public async Task Handle_ConsultaNegada_RecusaSemLerInscritos()
    {
        PrepararLote();
        _cenario.ComPermissoes(consultar: false, verIdentificadores: false);
        Result<LoteDeNotasDoEnemDto> resultado = await ConsultarAsync();
        resultado.Error!.Code.Should().Be(AcessoAoProcesso.NaoEncontrado().Code);
        await _cenario.Lotes.DidNotReceiveWithAnyArgs().ObterInscritosAsync(default!, default);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_FalhaAoRegistrarAcesso_NaoLeIdentificacoes()
    {
        PrepararLote();
        _cenario.ComPermissoes(consultar: true, verIdentificadores: true);
        _cenario.Verificador.RegistrarParaCadaAsync(default!, default!, default!, default, default)
            .ReturnsForAnyArgs(_ => Task.FromException(new InvalidOperationException("Falha no registro.")));
        Func<Task> consulta = async () => await ConsultarAsync();
        (await consulta.Should().ThrowAsync<InvalidOperationException>()).Which.Message.Should().Be("Falha no registro.");
        await _cenario.Lotes.DidNotReceiveWithAnyArgs().ObterIdentificacoesAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ComPermissao_ExibeIdentificadoresERegistraInscricoesDistintas()
    {
        PrepararLote();
        _cenario.ComPermissoes(consultar: true, verIdentificadores: true);
        LoteDeNotasDoEnemDto resultado = (await ConsultarAsync()).Value!;
        resultado.Ocorrencias!.Single(o => o.InscricaoId == _inscricao).NomeDoCandidato.Should().Be("Maria Teste Silva");
        resultado.Ocorrencias!.Single(o => o.InscricaoId == _inscricao).CpfMascarado.Should().Be("***.123.456-**");
        resultado.Ocorrencias!.Single(o => o.InscricaoId == null).NomeDoCandidato.Should().Be("Pessoa Teste Arquivo");
        resultado.Ocorrencias!.Single(o => o.InscricaoId == null).CpfMascarado.Should().Be("***.123.456-**");
        resultado.Ausentes.Should().HaveCount(2).And.OnlyContain(a => a.NomeDoCandidato == "Maria Teste Silva" && a.CpfMascarado == "***.123.456-**");
        await _cenario.Lotes.Received(1).ObterIdentificacoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Count == 2 && ids.Contains(_inscricao) && ids.Contains(_ausente)), Arg.Any<CancellationToken>());
        await _cenario.Verificador.Received(1).RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Is<IReadOnlyList<Guid>>(ids => ids.Count == 2 && ids.Contains(_inscricao) && ids.Contains(_ausente)), true, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ComPermissao_RegistraAcessoAntesDeLerIdentificacoes()
    {
        PrepararLote();
        _cenario.ComPermissoes(consultar: true, verIdentificadores: true);
        await ConsultarAsync();
        Received.InOrder(() =>
        {
            _ = _cenario.Verificador.RegistrarParaCadaAsync(Arg.Any<DecisaoPermitida>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<Guid>>(), true, Arg.Any<CancellationToken>());
            _ = _cenario.Lotes.ObterIdentificacoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Handle_LoteDeOutraEdicao_RecusaSemDecidirAcesso()
    {
        Result<LoteDeNotasDoEnemDto> resultado = await ConsultarAsync();
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.LoteNaoEncontrado);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().AvaliarAsync(default!, default!, default);
        await _cenario.Verificador.DidNotReceiveWithAnyArgs().RegistrarParaCadaAsync(default!, default!, default!, default, default);
        await _cenario.Lotes.DidNotReceiveWithAnyArgs().ObterIdentificacoesAsync(default!, default);
    }

    private void PrepararLote()
    {
        LoteDeNotasDoEnem lote = CriarLote();
        _cenario.Lotes.ObterComOcorrenciasAsync(default, default, default!, default, default).ReturnsForAnyArgs(lote);
        _cenario.Lotes.ObterAusentesDoLoteAsync(default, default).ReturnsForAnyArgs(new Dictionary<Guid, IReadOnlyList<string>> { [_inscricao] = ["LC"], [_ausente] = ["CH"] });
        _cenario.Lotes.ObterInscritosAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, InscritoDoLote>());
        _cenario.Lotes.ObterIdentificacoesAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, IdentificacaoDoInscrito>
        { [_inscricao] = new("Maria Teste Silva", "***.123.456-**"), [_ausente] = new("Maria Teste Silva", "***.123.456-**") });
    }

    private LoteDeNotasDoEnem CriarLote() => LoteDeNotasDoEnem.Registrar(
        new(_cenario.Enem.ProcessoId, _cenario.Enem.EtapaDoEnem.Id, "2025"), new("INEP_ENEM_RETORNO", "v1", new string('a', 64), new string('b', 64)),
        new("conta", null, DateTimeOffset.UnixEpoch), 3, Guid.NewGuid(),
        new ResultadoDoCruzamento([], [new(3, "***.123.456-**", "Pessoa Teste Arquivo", "F")],
            [new(_inscricao, [new LinhaEmConflito(1, "000000000001", Areas()), new LinhaEmConflito(2, "000000000002", Areas())])]), new([], []));

    private static ResultadoDaAreaNoRetorno[] Areas() =>
        [.. AreaDoEnem.Todas.Select(area => new ResultadoDaAreaNoRetorno(area, 0, SituacaoDaProvaNoEnem.Ausente))];

    private Task<Result<LoteDeNotasDoEnemDto>> ConsultarAsync()
    {
        AcessoAosIdentificadoresDoInscritoPeloInep acesso = _cenario.Acesso();
        var detalhes = new DetalheDoLoteDeNotasMontador(_cenario.Lotes, new ContextoDaVersaoFixadaResolver(_cenario.Processos, _cenario.Codecs), acesso);
        var query = new ObterLoteDeNotasQuery(_cenario.Enem.ProcessoId, _cenario.Enem.EtapaDoEnem.Id, "2025", _cenario.Enem.VersaoId, Guid.NewGuid());
        return ObterLoteDeNotasQueryHandler.Handle(query, _cenario.Enem.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _cenario.Lotes, detalhes, acesso, CancellationToken.None);
    }
}
