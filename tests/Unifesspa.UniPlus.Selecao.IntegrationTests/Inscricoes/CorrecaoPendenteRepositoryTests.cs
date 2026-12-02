namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CorrecaoPendenteRepositoryTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task GravarLerAtualizarERemover_CorrecaoPendente_PreservaConteudoCifrado()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        Guid preenchimento = await contexto.PreenchimentosDoFormulario.Where(p => p.InscricaoId == inscricao.Id).Select(p => p.Id).FirstAsync();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(inscricao.Id, preenchimento, inscricao.Formulario);
        Guid arquivo = Guid.NewGuid();
        correcao.MarcarRetirada(arquivo);
        CorrecaoPendenteRepository repositorio = new(contexto, cenario.Encryption, TimeProvider.System);
        await GravarEConferirAsync(contexto, repositorio, correcao);
        await AtualizarERemoverAsync(contexto, repositorio, correcao, arquivo);
    }

    private static async Task GravarEConferirAsync(UniPlusDbContext contexto, CorrecaoPendenteRepository repositorio, CorrecaoPendente correcao)
    {
        await repositorio.AdicionarAsync(correcao);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        byte[] cifrado = (await contexto.CorrecoesPendentes.SingleAsync(x => x.Id == correcao.Id)).ConteudoCifrado;
        Encoding.UTF8.GetString(cifrado).Should().NotContain(correcao.Formulario.Preenchimento.Respostas["CPF"].GetString()!);
        CorrecaoPendente lida = (await repositorio.ObterPorPreenchimentoAsync(correcao.PreenchimentoId))!;
        lida.Formulario.Should().Be(correcao.Formulario);
        lida.ArquivosRetirados.Should().BeEquivalentTo(correcao.ArquivosRetirados);
        (await repositorio.ObterPorInscricaoAsync(correcao.InscricaoId)).Should().ContainSingle();
    }

    private static async Task AtualizarERemoverAsync(UniPlusDbContext contexto, CorrecaoPendenteRepository repositorio, CorrecaoPendente correcao, Guid arquivo)
    {
        correcao.DesmarcarRetirada(arquivo);
        await repositorio.AtualizarAsync(correcao);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
        (await repositorio.ObterPorPreenchimentoAsync(correcao.PreenchimentoId))!.ArquivosRetirados.Should().BeEmpty();
        await repositorio.RemoverAsync(correcao);
        await contexto.SaveChangesAsync();
        (await repositorio.ObterPorPreenchimentoAsync(correcao.PreenchimentoId)).Should().BeNull();
    }
}
