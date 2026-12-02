namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CorrecaoPendenteRepositoryTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task GravarAsync_DoisFormulariosEnviados_GravaSomenteAlteradoEPreservaEnviados()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await cenario.GravarAsync(inscricao);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        await PrepararPreenchimentosAsync(contexto, inscricao.Id);
        List<PreenchimentoDoFormularioRecord> enviados = await EnviadosAsync(contexto, inscricao.Id);
        string respostasEnviadas = await RespostasEnviadasAsync(contexto, inscricao.Id);
        CorrecaoPendenteRepository repositorio = new(contexto, cenario.Encryption, TimeProvider.System);
        await ConferirGravacaoAsync(contexto, repositorio, inscricao, enviados);
        (await RespostasEnviadasAsync(contexto, inscricao.Id)).Should().Be(respostasEnviadas);
        (await EnviadosAsync(contexto, inscricao.Id)).Should().BeEquivalentTo(enviados);
    }

    private static async Task ConferirGravacaoAsync(UniPlusDbContext contexto, CorrecaoPendenteRepository repositorio, Inscricao inscricao, List<PreenchimentoDoFormularioRecord> enviados)
    {
        FormularioDaInscricao original = Formulario(inscricao, "inicial");
        await GravarAlteracaoAsync(contexto, repositorio, inscricao.Id, original, "primeira");
        CorrecaoPendenteRecord primeira = await contexto.CorrecoesPendentes.AsNoTracking().SingleAsync(x => x.InscricaoId == inscricao.Id);
        primeira.PreenchimentoId.Should().Be(enviados.Single(x => x.FormularioCodigo == "OUTRO").Id);
        await GravarAlteracaoAsync(contexto, repositorio, inscricao.Id, original, "segunda");
        CorrecaoPendenteRecord segunda = await contexto.CorrecoesPendentes.AsNoTracking().SingleAsync(x => x.InscricaoId == inscricao.Id);
        segunda.Id.Should().Be(primeira.Id);
        (await repositorio.ObterPorPreenchimentoAsync(segunda.PreenchimentoId))!.Formulario.Preenchimento.Respostas["B"].GetString().Should().Be("segunda");
        await VerificarUnicidadeERemocaoAsync(contexto, repositorio, segunda);
    }

    private static async Task PrepararPreenchimentosAsync(UniPlusDbContext contexto, Guid inscricaoId)
    {
        PreenchimentoDoFormularioRecord primeiro = await contexto.PreenchimentosDoFormulario.SingleAsync(p => p.InscricaoId == inscricaoId);
        primeiro.FormularioCodigo = "PRIMEIRO";
        primeiro.Situacao = SituacaoDoPreenchimento.Enviado;
        primeiro.EnviadoEm = primeiro.CreatedAt;
        contexto.PreenchimentosDoFormulario.Add(new PreenchimentoDoFormularioRecord
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = inscricaoId,
            FormularioCodigo = "OUTRO",
            FaseChave = primeiro.FaseChave,
            VersaoConfiguracaoId = primeiro.VersaoConfiguracaoId,
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Enviado,
            EnviadoEm = primeiro.EnviadoEm,
            CreatedAt = primeiro.CreatedAt
        });
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
    }

    private static Task<List<PreenchimentoDoFormularioRecord>> EnviadosAsync(UniPlusDbContext contexto, Guid id) =>
        contexto.PreenchimentosDoFormulario.AsNoTracking().Where(p => p.InscricaoId == id).ToListAsync();

    private static async Task<string> RespostasEnviadasAsync(UniPlusDbContext contexto, Guid id)
    {
        List<RespostaDaInscricaoRecord> respostas = await contexto.RespostasDaInscricao.AsNoTracking().Where(x => x.InscricaoId == id).OrderBy(x => x.Id).ToListAsync();
        List<EnderecoDaInscricaoRecord> enderecos = await contexto.EnderecosDaInscricao.AsNoTracking().Where(x => x.InscricaoId == id).OrderBy(x => x.Id).ToListAsync();
        List<OcorrenciaDeGrupoDaInscricaoRecord> ocorrencias = await contexto.OcorrenciasDeGrupoDaInscricao.AsNoTracking().Where(x => x.InscricaoId == id).OrderBy(x => x.Id).ToListAsync();
        List<AceiteDaInscricaoRecord> aceites = await contexto.AceitesDaInscricao.AsNoTracking().Where(x => x.InscricaoId == id).OrderBy(x => x.Id).ToListAsync();
        return JsonSerializer.Serialize(new { respostas, enderecos, ocorrencias, aceites });
    }

    private static FormularioDaInscricao Formulario(Inscricao inscricao, string valor)
    {
        Dictionary<string, JsonElement> respostas = new(inscricao.Formulario.Preenchimento.Respostas) { ["B"] = JsonSerializer.SerializeToElement(valor) };
        FormulariosDasRespostas mapa = new(new Dictionary<string, string> { ["CPF"] = "PRIMEIRO", ["B"] = "OUTRO" },
            new Dictionary<string, string>(), new Dictionary<string, string> { ["PRIMEIRO"] = "FASE", ["OUTRO"] = "FASE" });
        return FormularioDaInscricao.Reidratar(inscricao.Formulario.VersaoFormularioId, inscricao.Formulario.Preenchimento.ComRespostas(respostas),
            inscricao.Formulario.Derivados, inscricao.Formulario.DefinicoesDasRespostas, mapa);
    }

    private static async Task GravarAlteracaoAsync(UniPlusDbContext contexto, CorrecaoPendenteRepository repositorio, Guid id, FormularioDaInscricao original, string valor)
    {
        CorrecoesDaInscricao correcoes = await repositorio.ObterDaInscricaoAsync(id);
        Dictionary<string, JsonElement> respostas = new(original.Preenchimento.Respostas) { ["B"] = JsonSerializer.SerializeToElement(valor) };
        FormularioDaInscricao editado = FormularioDaInscricao.Reidratar(original.VersaoFormularioId, original.Preenchimento.ComRespostas(respostas),
            original.Derivados, original.DefinicoesDasRespostas, original.FormulariosDasRespostas);
        correcoes.Distribuir(editado, original);
        await repositorio.GravarAsync(correcoes);
        await contexto.SaveChangesAsync();
        contexto.ChangeTracker.Clear();
    }

    private static async Task VerificarUnicidadeERemocaoAsync(UniPlusDbContext contexto, CorrecaoPendenteRepository repositorio, CorrecaoPendenteRecord existente)
    {
        contexto.CorrecoesPendentes.Add(new CorrecaoPendenteRecord
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = existente.InscricaoId,
            PreenchimentoId = existente.PreenchimentoId,
            ConteudoCifrado = existente.ConteudoCifrado,
            CreatedAt = existente.CreatedAt
        });
        Func<Task> gravar = async () => await contexto.SaveChangesAsync();
        DbUpdateException erro = (await gravar.Should().ThrowAsync<DbUpdateException>()).Which;
        erro.InnerException.Should().BeOfType<PostgresException>().Which.SqlState.Should().Be(PostgresErrorCodes.UniqueViolation);
        contexto.ChangeTracker.Clear();
        CorrecaoPendente correcao = (await repositorio.ObterPorPreenchimentoAsync(existente.PreenchimentoId))!;
        await repositorio.RemoverAsync(correcao);
        await contexto.SaveChangesAsync();
        (await repositorio.ObterPorPreenchimentoAsync(existente.PreenchimentoId)).Should().BeNull();
    }
}
