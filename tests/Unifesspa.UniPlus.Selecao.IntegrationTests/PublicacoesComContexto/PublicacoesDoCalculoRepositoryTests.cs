namespace Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

[Trait("Category", "Integration")]
public sealed class PublicacoesDoCalculoRepositoryTests(BancoDasPublicacoesComContexto banco) : IClassFixture<BancoDasPublicacoesComContexto>
{
    [Fact(DisplayName = "O ato e o cálculo que ele publica são gravados juntos, e a correção repete o cálculo em registro próprio")]
    public async Task Adicionar_ComOAto_VoltaPeloAto()
    {
        CenarioDaPublicacaoDoCalculo cenario = await CriarAsync();
        AtoDoProcesso original = cenario.NovoAto();
        PublicacaoDoCalculo daOriginal = PublicacaoDoCalculo.Registrar(original, cenario.Calculo, cenario.ItemDoCalculo);
        AtoDoProcesso correcao = cenario.NovoAto(atoCorrigido: original.Id);

        await GravarAsync(original, daOriginal);
        await GravarAsync(correcao, PublicacaoDoCalculo.Repetir(correcao, daOriginal));

        (await LerAsync(original.Id)).Should().BeEquivalentTo(daOriginal);
        PublicacaoDoCalculo daCorrecao = (await LerAsync(correcao.Id))!;
        (daCorrecao.AtoDoProcessoId, daCorrecao.ProcessoSeletivoId, daCorrecao.CalculoId).Should().Be((correcao.Id, cenario.Processo, cenario.Calculo));
    }

    [Fact(DisplayName = "O ato que não publicou cálculo responde nulo")]
    public async Task ObterDoAto_SemCalculo_Nulo() => (await LerAsync((await CriarAsync()).Ato)).Should().BeNull();

    [Fact(DisplayName = "Dos atos informados voltam só os que publicaram cálculo, e nenhum dos que ficaram fora da pergunta")]
    public async Task ListarAtosComCalculo_EntreOsInformados()
    {
        CenarioDaPublicacaoDoCalculo cenario = await CriarAsync();
        AtoDoProcesso original = cenario.NovoAto();
        PublicacaoDoCalculo daOriginal = PublicacaoDoCalculo.Registrar(original, cenario.Calculo, cenario.ItemDoCalculo);
        AtoDoProcesso correcao = cenario.NovoAto(atoCorrigido: original.Id);
        await GravarAsync(original, daOriginal);
        await GravarAsync(correcao, PublicacaoDoCalculo.Repetir(correcao, daOriginal));

        await using MonolitoDbContext contexto = Contexto();
        IReadOnlySet<Guid> comCalculo = await new PublicacoesDoCalculoRepository(contexto).ListarAtosComCalculoAsync([original.Id, cenario.Ato]);

        comCalculo.Should().BeEquivalentTo([original.Id]);
    }

    private async Task<CenarioDaPublicacaoDoCalculo> CriarAsync()
    {
        await using NpgsqlConnection conexao = await banco.AbrirAsync();
        return await CenarioDaPublicacaoDoCalculo.CriarAsync(conexao);
    }

    private async Task GravarAsync(AtoDoProcesso ato, PublicacaoDoCalculo publicacao)
    {
        await using MonolitoDbContext contexto = Contexto();
        new PublicacoesDoCalculoRepository(contexto).Adicionar(publicacao);
        await new AtoDoProcessoRepository(contexto).AdicionarAsync(ato);
        await contexto.SaveChangesAsync();
    }

    private async Task<PublicacaoDoCalculo?> LerAsync(Guid ato)
    {
        await using MonolitoDbContext contexto = Contexto();
        return await new PublicacoesDoCalculoRepository(contexto).ObterDoAtoAsync(ato);
    }

    private MonolitoDbContext Contexto() => new(new DbContextOptionsBuilder<MonolitoDbContext>()
        .UseNpgsql(banco.Conexao).UseSnakeCaseNamingConvention().Options);
}
