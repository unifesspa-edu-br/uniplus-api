namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RegravacaoDeRespostasCifradasTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact]
    public async Task Salvar_RespostaCifradaAlterada_ConservaAOutraECifraONovoValor()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Salvar(inscricao, "documento inicial");
        await _cenario.GravarAsync(inscricao);
        Dictionary<string, byte[]> antes = await CifrasAsync(inscricao.Id);
        await AlterarAsync(inscricao.Id);
        Dictionary<string, byte[]> depois = await CifrasAsync(inscricao.Id);
        depois["RG_NUMERO"].Should().Equal(antes["RG_NUMERO"]);
        depois["DOCUMENTO_IDENTIFICACAO_NUMERO"].Should().NotEqual(antes["DOCUMENTO_IDENTIFICACAO_NUMERO"]);
        byte[] plano = await _cenario.Encryption.DecryptAsync(SelecaoEncryptionKeys.IdentificadoresAesGcm, depois["DOCUMENTO_IDENTIFICACAO_NUMERO"]);
        JsonSerializer.Deserialize<string>(plano).Should().Be("documento alterado");
    }

    private static void Salvar(Inscricao inscricao, string documento)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.ParaValidacao(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(("RG_NUMERO", "rg ficticio"), ("DOCUMENTO_IDENTIFICACAO_NUMERO", documento)), SemGrupos(), []);
        inscricao.Salvar(preenchimento, Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
    }

    private async Task AlterarAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        InscricaoRepository repositorio = _cenario.Repositorio(db);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(id))!;
        Salvar(inscricao, "documento alterado");
        await repositorio.AtualizarAsync(inscricao);
        await db.SaveChangesAsync();
    }

    private async Task<Dictionary<string, byte[]>> CifrasAsync(Guid id)
    {
        List<(string Dado, byte[] Cifra)> linhas = await _cenario.ConsultarAsync("""
            SELECT codigo_do_dado, valor_cifrado FROM selecao.respostas_da_inscricao
            WHERE inscricao_id = @id AND codigo_do_dado IN ('RG_NUMERO', 'DOCUMENTO_IDENTIFICACAO_NUMERO')
            """, id, static r => (r.GetString(0), r.GetFieldValue<byte[]>(1)));
        return linhas.ToDictionary(static l => l.Dado, static l => l.Cifra, StringComparer.Ordinal);
    }
}
