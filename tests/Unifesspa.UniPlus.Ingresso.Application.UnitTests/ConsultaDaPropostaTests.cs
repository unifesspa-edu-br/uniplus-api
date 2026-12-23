namespace Unifesspa.UniPlus.Ingresso.Application.UnitTests;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

using static CenarioDaProposta;

public sealed class ConsultaDaPropostaTests
{
    private readonly CenarioDaProposta _cenario = new();
    private readonly IChamadaRepository _chamadas = Substitute.For<IChamadaRepository>();

    [Fact(DisplayName = "A consulta traz os totais por curso e modalidade utilizada, sem pessoa alguma")]
    public async Task Obter_ResultadoPublicado_DevolveOsTotais()
    {
        PropostaDaChamadaDto proposta = (await ObterAsync()).Value!;

        proposta.TotalDeConvocados.Should().Be(3);
        proposta.ResumoDaProposta.Should().HaveLength(64);
        proposta.Cursos.Select(curso => (curso.Curso.Codigo, curso.VagasOfertadas, curso.VagasSemCandidato))
            .Should().Equal(("ENGENHARIA_MARABA", 30, 29), ("MEDICINA_MARABA", 40, 38));
        proposta.Cursos[1].Convocados.Should().Equal(
            new ConvocadosNaModalidadeDto("AC", "Ampla concorrência", 1),
            new ConvocadosNaModalidadeDto("LB_PPI", "Cota PPI", 1));
    }

    [Fact(DisplayName = "A chamada já publicada recusa antes de ler o resultado")]
    public async Task Obter_NumeroJaUsado_NaoLeOResultado()
    {
        _chamadas.ExisteNumeroAsync(Processo, Chave, 1, Arg.Any<CancellationToken>()).Returns(true);

        Result<PropostaDaChamadaDto> resultado = await ObterAsync();

        resultado.Error!.Code.Should().Be(ChamadaErrorCodes.NumeroJaUsado);
        _cenario.Classificacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "A fase que não se lê na versão vigente é recusada sem ler chamada nem resultado")]
    public async Task Obter_FaseInexistente_Recusa()
    {
        _cenario.Fases.LerAsync(Processo, Fase, Agora, Arg.Any<CancellationToken>()).Returns(
            Result<FaseNaVersaoVigente>.Failure(new DomainError("ProcessoSeletivo.NaoEncontrado", "Processo não encontrado.")));

        Result<PropostaDaChamadaDto> resultado = await ObterAsync();

        resultado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
        _chamadas.ReceivedCalls().Should().BeEmpty();
        _cenario.Classificacoes.ReceivedCalls().Should().BeEmpty();
    }

    [Fact(DisplayName = "As recusas da montagem chegam todas à consulta")]
    public async Task Obter_VariasRecusas_DevolveTodas()
    {
        _cenario.SemResultado(SituacaoDoDefinitivo.SemDefinitivo);
        _cenario.ComReserva(1);

        Result<PropostaDaChamadaDto> resultado = await ObterAsync();

        resultado.Errors.Select(recusa => recusa.Error.Code).Should().Equal(
            ChamadaErrorCodes.ClassificacaoNaoPublicada, ChamadaErrorCodes.ListaDeEsperaIndisponivel);
    }

    private Task<Result<PropostaDaChamadaDto>> ObterAsync() =>
        new ConsultaDaProposta(
                _cenario.Fases, _chamadas, new MontagemDaProposta(_cenario.Fases, _cenario.Classificacoes),
                new FakeTimeProvider(Agora))
            .ObterAsync(new PedidoDaProposta(Processo, Fase, 1), CancellationToken.None);
}
