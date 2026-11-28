namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport.CenariosDeDefinirEtapas;

public sealed class DefinirEtapasIdRepetidoJuntoDasDemaisRecusasTests
{
    private static readonly DateTimeOffset Inicio = new(2027, 3, 10, 9, 0, 0, TimeSpan.FromHours(-3));
    private static readonly DateTimeOffset FimAntesDoInicio = Inicio.AddDays(-1);

    [Fact(DisplayName = "O id repetido sai na mesma resposta das recusas de forma, depois delas, na ordem das etapas")]
    public async Task Handle_IdRepetidoComRecusasDeForma_ListaFormaPorPosicaoDepoisOsIds()
    {
        Guid id = Guid.CreateVersion7();
        EtapaProcessoInput[] etapas =
        [
            EtapaInput(" ", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 3m, null, 1, id),
            EtapaInput("Redação", CaraterEtapa.Classificatoria, TipoRedacaoOrigemId, 0m, null, 2, id) with { Inicio = Inicio, Fim = FimAntesDoInicio },
            EtapaInput("Entrevista", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 2m, null, 3, id),
        ];

        Result resultado = await ExecutarSemGravar(etapas);

        resultado.Errors.Select(static e => e.Field).Should().Equal(
            "etapas[0].nome", "etapas[1].peso", "etapas[1].fim", "etapas[1].id", "etapas[2].id");
        resultado.Error!.Code.Should().Be(resultado.Errors[0].Error.Code);
        resultado.Error.Code.Should().NotBe("ProcessoSeletivo.IdEtapaDuplicado");
    }

    [Fact(DisplayName = "Só com o id repetido, o período invertido da etapa vem antes da recusa do id")]
    public async Task Handle_SoIdRepetidoComPeriodoInvertido_ListaOPeriodoDepoisOId()
    {
        Guid id = Guid.CreateVersion7();
        EtapaProcessoInput[] etapas =
        [
            EtapaInput("Prova Objetiva", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 3m, null, 1, id),
            EtapaInput("Redação", CaraterEtapa.Classificatoria, TipoRedacaoOrigemId, 2m, null, 2, id) with { Inicio = Inicio, Fim = FimAntesDoInicio },
        ];

        Result resultado = await ExecutarSemGravar(etapas);

        resultado.Errors.Select(static e => e.Field).Should().Equal("etapas[1].fim", "etapas[1].id");
        resultado.Error!.Code.Should().NotBe("ProcessoSeletivo.IdEtapaDuplicado");
    }

    [Fact(DisplayName = "Só o id repetido abre a resposta com o código do id repetido, e a primeira ocorrência não é recusada")]
    public async Task Handle_SoIdRepetido_AbreComOCodigoDoIdESemRecusarAPrimeira()
    {
        Guid id = Guid.CreateVersion7();
        EtapaProcessoInput[] etapas =
        [
            EtapaInput("Prova Objetiva", CaraterEtapa.Classificatoria, TipoProvaObjetivaOrigemId, 3m, null, 1, id),
            EtapaInput("Redação", CaraterEtapa.Classificatoria, TipoRedacaoOrigemId, 2m, null, 2, id),
        ];

        Result resultado = await ExecutarSemGravar(etapas);

        resultado.Errors.Select(static e => e.Field).Should().Equal("etapas[1].id");
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.IdEtapaDuplicado");
        resultado.Errors.Should().OnlyContain(e => !e.Error.Message.Contains(id.ToString(), StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<Result> ExecutarSemGravar(EtapaProcessoInput[] etapas)
    {
        ProcessoSeletivo processo = ProcessoSemEtapas();
        ITipoEtapaReader tipoEtapaReader = ReaderPadrao();
        IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();

        Result resultado = await Executar(new DefinirEtapasCommand(processo.Id, etapas), RepositorioCom(processo), unitOfWork, tipoEtapaReader);

        resultado.IsFailure.Should().BeTrue();
        processo.Etapas.Should().BeEmpty();
        await tipoEtapaReader.DidNotReceiveWithAnyArgs().ObterAtivoPorIdAsync(default, default);
        await unitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
        return resultado;
    }
}
