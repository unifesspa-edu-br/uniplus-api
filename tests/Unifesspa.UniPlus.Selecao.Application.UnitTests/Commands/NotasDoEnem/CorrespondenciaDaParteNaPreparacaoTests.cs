namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

public sealed class CorrespondenciaDaParteNaPreparacaoTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025", "2024");
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly IIndiceCegoDoCpf _indices = Substitute.For<IIndiceCegoDoCpf>();
    private readonly ILoteDeNotasDoEnemRepository _lotes = Substitute.For<ILoteDeNotasDoEnemRepository>();
    private readonly IResolvedorFusoInstitucional _fuso = Substitute.For<IResolvedorFusoInstitucional>();
    private readonly Guid[] _ids = [.. Enumerable.Range(0, 2).Select(_ => Guid.NewGuid()).Order()];
    private readonly GeracaoDeEnvioAoInep _envio;

    public CorrespondenciaDaParteNaPreparacaoTests()
    {
        _envio = GeracaoDeEnvioAoInep.Registrar(new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025"), OrigemDoAtoDeTeste.Nova(),
            "envio", "v1", new string('a', 64), new("teste", null, DateTimeOffset.UtcNow), _ids);
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _envio.Id, Arg.Any<CancellationToken>()).Returns(_envio);
        _geracoes.ObterIdDoEnvioAtualAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", Arg.Any<CancellationToken>()).Returns(_envio.Id);
        _fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        _indices.CalcularAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(c => (IReadOnlyDictionary<string, IndiceCegoDoCpf>)c.Arg<IReadOnlyCollection<string>>().ToDictionary(x => x, Indice));
        _inscritos.ListarIndicesDasInscricoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([.. PersonasDeTeste.Candidatas.Take(2).Select(p => Indice(p.Cpf))]);
    }

    private static IndiceCegoDoCpf Indice(string cpf) => IndiceCegoDoCpf.De(Encoding.UTF8.GetBytes($"indice:{cpf}"));

    private ImportarNotasDoEnemCommand Comando(params int[] pessoas) => new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id,
        "2025", _cenario.AtoAutorizado(), "INEP_ENEM_RETORNO", "v1", Bytes([.. pessoas.Select((p, i) => Linha(PersonasDeTeste.Candidatas[p], i + 1))]),
        new(_envio.Id.ToString(), "1"));

    private Task<Result<ImportacaoDeNotasPreparada>> Preparar(ImportarNotasDoEnemCommand comando) =>
        new PreparacaoDaImportacaoDeNotas(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _indices, _fuso,
            new RelogioFixo(CenarioDoEnemDeTeste.DepoisDoEncerramento), new(_geracoes), _inscritos,
            new(_lotes, Substitute.For<IRecebimentoDeParteDoEnvioRepository>(), _geracoes, _cenario.Preliminar())).PrepararAsync(comando, CancellationToken.None);

    [Fact]
    public async Task Preparar_EnvioInexistente_RecusaSemConsultarIndices()
    {
        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(Comando(0) with { Parte = new(Guid.NewGuid().ToString(), "1") });
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarIndicesDasInscricoesAsync(default!, default);
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("2")]
    public async Task Preparar_ParteInexistente_Recusa(string numero)
    {
        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(Comando(0) with { Parte = new(_envio.Id.ToString(), numero) });
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ParteDoEnvioNaoEncontrada);
    }

    [Fact]
    public async Task Preparar_EnvioDeOutraEdicao_RecusaComoInexistente()
    {
        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(Comando(0) with { Edicao = "2024" });
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarIndicesDasInscricoesAsync(default!, default);
    }

    [Fact]
    public async Task Preparar_MenosPessoasELinhaRepetida_AceitaEConsultaIdsDaParte()
    {
        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(Comando(0, 0));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Parte.Should().Be(new ParteInformadaDoRetorno(_envio.Id, 1));
        await _lotes.DidNotReceiveWithAnyArgs().ObterImportacaoDoMesmoArquivoAsync(default, default, default!, default!, default);
        await _inscritos.Received(1).ListarIndicesDasInscricoesAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(_ids)), Arg.Any<CancellationToken>());
        await _indices.Received(1).CalcularAsync(Arg.Is<IReadOnlyCollection<string>>(cpfs => cpfs.Count == 1), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Preparar_MaisCpfsQuePessoas_RecusaSemIndices()
    {
        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(Comando(0, 1, 2));
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.RetornoNaoCorrespondeAParte);
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarIndicesDasInscricoesAsync(default!, default);
    }

    [Fact]
    public async Task Preparar_CpfForaDaParte_RecusaSemDadosPessoais()
    {
        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(Comando(0, 2));
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.RetornoNaoCorrespondeAParte);
        resultado.Error.Message.Should().Be("1 CPF do arquivo não pertencem à parte informada.");
        resultado.Error.Message.Should().NotContain(PersonasDeTeste.Candidatas[2].Cpf).And.NotContain("indice:");
    }

    [Fact]
    public async Task Preparar_CpfForaDaParteDepoisDoPreliminar_SomaARecusaDaPublicacao()
    {
        _cenario.PublicarResultadoDaClassificacao(PapelDaPublicacaoPrevista.Preliminar);

        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(Comando(0, 2));

        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            NotasDoEnemErrorCodes.RetornoNaoCorrespondeAParte, NotasDoEnemErrorCodes.ArquivoDepoisDaPublicacao);
    }

    [Fact]
    public async Task Preparar_EstruturaInvalida_NaoConsultaIndices()
    {
        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(Comando(0) with { Conteudo = [] });
        resultado.Error!.Code.Should().Be(NotasDoEnemErrorCodes.ArquivoVazio);
        await _indices.DidNotReceiveWithAnyArgs().CalcularAsync(default!, default);
        await _inscritos.DidNotReceiveWithAnyArgs().ListarIndicesDasInscricoesAsync(default!, default);
    }

    [Fact]
    public async Task Preparar_ParteEscopoELeiauteInvalidos_AcumulaNaOrdem()
    {
        ImportarNotasDoEnemCommand comando = Comando(0) with { Parte = new(null, null), EtapaProcessoId = _cenario.EtapaSemEnem.Id, LeiauteCodigo = "invalido" };
        Result<ImportacaoDeNotasPreparada> resultado = await Preparar(comando);
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada,
            NotasDoEnemErrorCodes.ParteDoEnvioNaoInformada, NotasDoEnemErrorCodes.EtapaSemNotaDoEnem, NotasDoEnemErrorCodes.LeiauteIndisponivel);
    }
}
