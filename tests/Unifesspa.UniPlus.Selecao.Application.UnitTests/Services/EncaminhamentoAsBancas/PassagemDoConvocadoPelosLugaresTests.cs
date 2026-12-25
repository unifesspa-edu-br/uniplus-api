namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PassagemDoConvocadoPelosLugaresTests
{
    private const string Convocada = "LB_PPI";
    private static readonly PredicadoDnf ComDeficienciaFisica = ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.Deficiencia, Operador.Igual, "FISICA");
    private readonly CenarioDosDadosAnalisados _cenario = new();

    [Fact(DisplayName = "Quando a modalidade da convocação basta, as respostas não são lidas")]
    public async Task ModalidadeBasta_NaoLeRespostas()
    {
        Result<IReadOnlyList<Ternario>> passagens = await ApurarAsync(
            null, BancasDaChamadaDeTeste.Convocado(Convocada), BancasDaChamadaDeTeste.Convocado("LI_PCD"));

        passagens.Value.Should().Equal(Ternario.Verdadeiro, Ternario.Verdadeiro, Ternario.Falso);
        _cenario.Inscricoes.ReceivedCalls().Should().BeEmpty();
        _cenario.Respostas.ReceivedCalls().Should().BeEmpty();
    }

    [Theory(DisplayName = "Quando a condição cita uma resposta, ela decide, e a ordem dos lugares se mantém")]
    [InlineData("FISICA", Ternario.Verdadeiro)]
    [InlineData("VISUAL", Ternario.Falso)]
    public async Task CondicaoCitaResposta_ARespostaDecide(string resposta, Ternario esperada)
    {
        _cenario.Responder(CenarioDosDadosAnalisados.Deficiencia, resposta);

        Result<IReadOnlyList<Ternario>> passagens = await ApurarAsync(
            BancasDaChamadaDeTeste.Convocado("LI_PCD"), ComDeficienciaFisica, BancasDaChamadaDeTeste.Convocado(Convocada));

        passagens.Value.Should().Equal(Ternario.Falso, esperada, Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "A condição que cita a modalidade e uma resposta usa as duas")]
    public async Task CondicaoCitaModalidadeEResposta_UsaAsDuas()
    {
        _cenario.Responder(CenarioDosDadosAnalisados.Deficiencia, "FISICA");

        Result<IReadOnlyList<Ternario>> passagens = await ApurarAsync(ExibicaoDeTeste.QuandoTodas(
            (BancasDaChamadaDeTeste.ModalidadeDaConvocacao, Operador.Igual, Convocada), (CenarioDosDadosAnalisados.Deficiencia, Operador.Igual, "FISICA")));

        passagens.Value.Should().Equal(Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "Sem inscrição enviada, o lugar que depende das respostas fica indeterminado e os demais se decidem")]
    public async Task InscricaoNaoEnviada_SoFicaIndeterminadoOQueDependeDasRespostas()
    {
        _cenario.Situacao = SituacaoInscricao.Cancelada;

        Result<IReadOnlyList<Ternario>> passagens = await ApurarAsync(ComDeficienciaFisica, BancasDaChamadaDeTeste.Convocado(Convocada));

        passagens.Value.Should().Equal(Ternario.Indeterminado, Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "Sem a resposta de uma pergunta obrigatória, o lugar que depende dela fica indeterminado")]
    public async Task RespostaObrigatoriaAusente_FicaIndeterminado()
    {
        _cenario.CorOuRacaObrigatoria = true;

        Result<IReadOnlyList<Ternario>> passagens = await ApurarAsync(
            ExibicaoDeTeste.Quando(CenarioDosDadosAnalisados.CorOuRaca, Operador.Igual, "PARDA"));

        passagens.Value.Should().Equal(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "Quando a versão que a inscrição fixou não é lida, a apuração falha em vez de decidir")]
    public async Task VersaoDaInscricaoNaoLida_Falha()
    {
        _cenario.Processos.ObterVersoesAsync(default, default).ReturnsForAnyArgs((IReadOnlyList<VersaoConfiguracao>)[]);

        (await ApurarAsync(ComDeficienciaFisica)).IsFailure.Should().BeTrue();
    }

    [Fact(DisplayName = "Sem o fuso institucional, a apuração falha em vez de decidir")]
    public async Task SemFuso_Falha()
    {
        _cenario.Fuso.Resolver().Returns(Result<TimeZoneInfo>.Failure(new DomainError("Fuso.Teste", "Sem fuso.")));

        (await ApurarAsync(ComDeficienciaFisica)).IsFailure.Should().BeTrue();
    }

    private async Task<Result<IReadOnlyList<Ternario>>> ApurarAsync(params PredicadoDnf?[] condicoes)
    {
        _cenario.Publicar([]);
        Result<IReadOnlyDictionary<Guid, IReadOnlyList<Ternario>>> porInscricao =
            await new PassagemDoConvocadoPelosLugares(_cenario.Inscricoes, _cenario.Resolucao()).ApurarAsync(_cenario.ProcessoId, 1,
                [.. condicoes.Select(static condicao => new LugarQueRecebeConvocados(Guid.CreateVersion7(), null, condicao, [], []))],
                (Convocada, [_cenario.InscricaoId]), CancellationToken.None);
        return porInscricao.IsSuccess
            ? Result<IReadOnlyList<Ternario>>.Success(porInscricao.Value![_cenario.InscricaoId])
            : Result<IReadOnlyList<Ternario>>.Failure(porInscricao.Error!);
    }
}
