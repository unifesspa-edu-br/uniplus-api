namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.NotasDoEnem;

using System.Text;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

public sealed class PartesEmFormatosDiferentesTests
{
    private readonly CenarioDoEnemDeTeste _cenario = new("2025");
    private readonly IGeracaoDeEnvioAoInepRepository _geracoes = Substitute.For<IGeracaoDeEnvioAoInepRepository>();
    private readonly IInscritosDaEdicaoDoEnem _inscritos = Substitute.For<IInscritosDaEdicaoDoEnem>();
    private readonly IIndiceCegoDoCpf _indices = Substitute.For<IIndiceCegoDoCpf>();
    private readonly IResolvedorFusoInstitucional _fuso = Substitute.For<IResolvedorFusoInstitucional>();
    private readonly GeracaoDeEnvioAoInep _envio;

    public PartesEmFormatosDiferentesTests()
    {
        _envio = GeracaoDeEnvioAoInep.Registrar(new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025"), OrigemDoAtoDeTeste.Nova(),
            "envio", "v1", new string('a', 64), new("teste", null, DateTimeOffset.UtcNow),
            [.. Enumerable.Range(0, GeracaoDeEnvioAoInep.LimiteDeInscricoesPorParte + 1).Select(static _ => Guid.NewGuid())]);
        _geracoes.ObterAsync(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _envio.Id, Arg.Any<CancellationToken>()).Returns(_envio);
        _fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        _indices.CalcularAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(c => (IReadOnlyDictionary<string, IndiceCegoDoCpf>)c.Arg<IReadOnlyCollection<string>>().ToDictionary(x => x, Indice));
        InscritosDaParte(1, PersonasDeTeste.Candidatas[0]);
        InscritosDaParte(2, PersonasDeTeste.Candidatas[1]);
    }

    // Cada parte devolve só a sua pessoa: o arquivo conferido contra a parte errada seria recusado.
    private void InscritosDaParte(int parte, PersonasDeTeste.PessoaFicticia pessoa) =>
        _inscritos.ListarIndicesDasInscricoesAsync(
                Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.SequenceEqual(_envio.InscricaoIdsDaParte(parte))),
                Arg.Any<CancellationToken>())
            .Returns([Indice(pessoa.Cpf)]);

    private static IndiceCegoDoCpf Indice(string cpf) => IndiceCegoDoCpf.De(Encoding.UTF8.GetBytes($"indice:{cpf}"));

    private Task<Result<ImportacaoDeNotasPreparada>> Preparar(string versao, int parte, string linha) =>
        new PreparacaoDaImportacaoDeNotas(_cenario.Escopos(CenarioDoEnemDeTeste.DepoisDoEncerramento), _indices, _fuso,
            new RelogioFixo(CenarioDoEnemDeTeste.DepoisDoEncerramento), new(_geracoes), _inscritos,
            new(Substitute.For<ILoteDeNotasDoEnemRepository>(), Substitute.For<IRecebimentoDeParteDoEnvioRepository>(), _geracoes, _cenario.Preliminar())).PrepararAsync(
                new(_cenario.ProcessoId, _cenario.EtapaDoEnem.Id, "2025", _cenario.AtoAutorizado(), "INEP_ENEM_RETORNO", versao,
                    Bytes([linha]), new(_envio.Id.ToString(), $"{parte}")),
                CancellationToken.None);

    [Fact(DisplayName = "o mesmo envio aceita uma parte no formato de 20 campos e outra no de 16")]
    public async Task Preparar_UmaParteEmCadaFormato_AceitaAsDuas()
    {
        Result<ImportacaoDeNotasPreparada> primeira = await Preparar("v1", 1, Linha(PersonasDeTeste.Candidatas[0], 1));
        Result<ImportacaoDeNotasPreparada> segunda = await Preparar("v2", 2, LinhaDe16Campos(PersonasDeTeste.Candidatas[1], 2));

        primeira.IsSuccess.Should().BeTrue(primeira.Error?.Message);
        segunda.IsSuccess.Should().BeTrue(segunda.Error?.Message);
        (primeira.Value!.LeiauteVersao, primeira.Value.Parte.NumeroDaParte).Should().Be(("v1", 1));
        (segunda.Value!.LeiauteVersao, segunda.Value.Parte.NumeroDaParte).Should().Be(("v2", 2));
    }
}
