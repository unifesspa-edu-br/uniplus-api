namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class GravacaoDosTermosComRecusasJuntasTests
{
    [Fact]
    public async Task Handle_ListaAusenteEFormularioInexistente_AcumulaRecusasEmOrdem()
    {
        Result resultado = await GravarAsync("INEXISTENTE", null);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos", TermoExigidoFormularioErrorCodes.EntradaMalformada),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
    }

    [Fact]
    public async Task Handle_CodigoForaDoFormatoETermoSemRegras_AcumulaRecusasEmOrdem()
    {
        TermoExigidoInput termo = new("TERMO", 0, null, null);

        Result resultado = await GravarAsync("codigo inválido", [termo]);

        resultado.Errors.Select(static erro => (erro.Field, erro.Error.Code)).Should().Equal(
            ("termos[0].regras.obrigatoriedade", TermoExigidoFormularioErrorCodes.ObrigatoriedadeInvalida),
            (null, FormularioProcessoErrorCodes.NaoEncontrado));
        resultado.Errors.Should().OnlyContain(static erro => !erro.Error.Message.Contains("codigo inválido", StringComparison.Ordinal));
    }

    private static async Task<Result> GravarAsync(string codigo, IReadOnlyList<TermoExigidoInput>? termos)
    {
        ProcessoSeletivo processo = ApoioDaCascataDeRemanejamento.NovoProcesso();
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(processo.Id, Arg.Any<CancellationToken>()).Returns(processo);
        return await DefinirTermosDoFormularioCommandHandler.Handle(
            new(processo.Id, codigo, termos), repositorio, Substitute.For<IDadoCandidatoReader>(),
            Substitute.For<IModalidadeReader>(), Substitute.For<ITermoConsentimentoReader>(),
            Substitute.For<IUnitOfWork>(), CancellationToken.None);
    }
}
