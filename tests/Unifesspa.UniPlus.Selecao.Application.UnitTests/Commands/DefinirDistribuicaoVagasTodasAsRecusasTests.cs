namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDaDistribuicaoDeVagas;

public sealed class DefinirDistribuicaoVagasTodasAsRecusasTests
{
    [Fact]
    public async Task Handle_RecusasDaDistribuicao_PropagaTodas()
    {
        ProcessoSeletivo processo = NovoProcesso();
        Guid oferta = Guid.CreateVersion7();
        (Guid primeira, Guid segunda) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        Mocks mocks = NovosMocks(processo, processo.Id).ComOferta(oferta).ComRegraInstitucional().ComModalidadeAmpla(primeira);
        mocks.ModalidadeReader.ObterPorIdAsync(segunda, Arg.Any<CancellationToken>())
            .Returns(NovaModalidadeAmpla(segunda) with { AcaoQuandoIndeferido = "RETIRA_A_MODALIDADE" });

        Result<IReadOnlyList<ConfiguracaoDistribuicaoVagasDto>> resultado = await mocks.DefinirAsync(ComandoDaDistribuicao(processo,
            DistribuicaoInstitucional(oferta, primeira, 10), DistribuicaoInstitucional(oferta, segunda, 10)));

        resultado.Errors.Select(static erro => (erro.Error.Code, erro.Field)).Should().Equal(
            (DistribuicaoDeVagasErrorCodes.OfertaDeCursoDuplicada, null),
            (DistribuicaoDeVagasErrorCodes.AcaoQuandoIndeferidoDivergente, null));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
