namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CifraDaCorrecaoPendenteTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task Obter_CorrecaoAntigaCifrada_DecifraConteudo()
    {
        const string conteudo = "resposta antiga ficticia";
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext db = cenario.CriarDbContext();
        await MarcarEnviadoAsync(db, inscricao.Id);
        CorrecaoPendenteRepository repositorio = new(db, cenario.Encryption, TimeProvider.System);
        await GravarCorrecaoAntigaAsync(db, repositorio, inscricao, conteudo);
        byte[] cifrado = (await db.CorrecoesPendentes.AsNoTracking().SingleAsync(c => c.InscricaoId == inscricao.Id)).ConteudoCifrado;
        cifrado.AsSpan().IndexOf(Encoding.UTF8.GetBytes(conteudo)).Should().Be(-1);
        (await repositorio.ObterDaInscricaoAsync(inscricao.Id)).Todas.Single().Formulario.Preenchimento.Respostas["NOME_SOCIAL"].GetString().Should().Be(conteudo);
    }

    private static async Task MarcarEnviadoAsync(UniPlusDbContext db, Guid inscricaoId)
    {
        PreenchimentoDoFormularioRecord preenchimento = await db.PreenchimentosDoFormulario.SingleAsync(p => p.InscricaoId == inscricaoId);
        preenchimento.Situacao = SituacaoDoPreenchimento.Enviado;
        preenchimento.EnviadoEm = preenchimento.CreatedAt;
        await db.SaveChangesAsync();
    }

    private static async Task GravarCorrecaoAntigaAsync(UniPlusDbContext db, CorrecaoPendenteRepository repositorio, Inscricao inscricao, string conteudo)
    {
        FormularioDaInscricao formulario = inscricao.Formulario;
        Dictionary<string, JsonElement> respostas = new(formulario.Preenchimento.Respostas) { ["NOME_SOCIAL"] = JsonSerializer.SerializeToElement(conteudo) };
        FormularioDaInscricao antigo = FormularioDaInscricao.Reidratar(formulario.VersaoFormularioId, formulario.Preenchimento.ComRespostas(respostas),
            formulario.Derivados, formulario.DefinicoesDasRespostas, formulario.FormulariosDasRespostas);
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(inscricao.Id);
        correcoes.DoFormulario(formulario.FormulariosDasRespostas.FormularioDoDado("NOME_SOCIAL")!, antigo);
        await repositorio.GravarAsync(correcoes);
        await db.SaveChangesAsync();
    }
}
