namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaColetaDeDados;

public sealed class ObrigatoriedadeRecusadaDoGrupoTests
{
    [Theory]
    [InlineData(false, false, VinculoCatalogoErrorCodes.DadoDesativado)]
    [InlineData(true, false, VinculoCatalogoErrorCodes.ValorDesativado)]
    [InlineData(false, true, VinculoCatalogoErrorCodes.DadoDesativado)]
    public async Task Handle_ObrigatoriedadeRecusadaComVinculoDesativado_AcumulaAsRecusas(bool valorDesativado, bool exibicaoRepete, string codigo)
    {
        ProcessoSeletivo processo = ProcessoEmRascunho();
        Mocks mocks = NovosMocks(processo, processo.Id);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            CatalogoDoConjuntoBasico.Com([.. VocabularioSeed().Select(d => Ajustar(d, valorDesativado))]));
        GrupoColetadoInput grupo = Grupo(valorDesativado, exibicaoRepete);

        Result resultado = await HandleAsync(mocks, ComGrupo(processo, grupo));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("grupos[0].regras.obrigatoriedade", "DadoColetado.ObrigatoriedadeInvalida"),
            (null, codigo));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    private static GrupoColetadoInput Grupo(bool valorDesativado, bool exibicaoRepete) => Composicao() with
    {
        Regras = new ExibicaoEObrigatoriedadeInput(
            new ObrigatoriedadeInput("SEMPRE", [[CondicaoDoGrupo(valorDesativado)]]),
            exibicaoRepete ? [[CondicaoDoGrupo(valorDesativado)]] : null),
    };

    private static CondicaoPrecondicaoInput CondicaoDoGrupo(bool valorDesativado) =>
        Condicao(valorDesativado ? "COR_RACA" : "BAIXA_RENDA", "IGUAL", valorDesativado ? "PRETA" : true);

    private static DadoCandidatoView Ajustar(DadoCandidatoView dado, bool valorDesativado) => (dado.Codigo, valorDesativado) switch
    {
        ("BAIXA_RENDA", false) => dado with { Ativo = false },
        ("COR_RACA", true) => dado with { ValoresDominioDeclarados = [new("PRETA", "Preta", 0, false)] },
        _ => dado,
    };
}
