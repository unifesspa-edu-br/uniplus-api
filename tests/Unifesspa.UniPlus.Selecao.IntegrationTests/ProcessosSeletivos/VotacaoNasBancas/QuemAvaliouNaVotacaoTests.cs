namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>Quem avaliou por votação é a composição que a votação encerrada registrou.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class QuemAvaliouNaVotacaoTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Todos os integrantes da votação encerrada constam como quem avaliou, tenham ou não votado")]
    public async Task VotacaoEncerrada_TrazTodosOsIntegrantes()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro);
        await banca.VotarComSucessoAsync(banca.Presidencia, cadastro);
        using HttpResponseMessage encerramento = await banca.EncerrarAsync(banca.Presidencia, cadastro);
        encerramento.StatusCode.Should().Be(HttpStatusCode.Created);
        await using UniPlusDbContext contexto = AssuncaoPelaRotaDeTeste.CriarContexto(fixture);

        ILookup<Guid, PessoaDaBanca> quem = await new AvaliacoesDaConvocacaoRepository(contexto, AssuncaoNaTransacaoDeTeste.Espera)
            .ListarQuemAvaliouAsync([cadastro.AvaliacaoId], CancellationToken.None);

        quem[cadastro.AvaliacaoId].Select(static pessoa => pessoa.ContaId).Should().BeEquivalentTo(
            [banca.Integrante.Pessoa.Conta, banca.Presidencia.Pessoa.Conta, banca.Vice.Pessoa.Conta]);
    }
}
