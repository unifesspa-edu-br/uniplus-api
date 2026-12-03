namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class CifrasCompartilhadasNoEscopoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Atualizar_AposConsultaDoDono_ReaproveitaConformeMemoriaEValor(bool alterar, bool separarMemorias)
    {
        Inscricao original = await PrepararAsync();
        List<RespostaDaInscricaoRecord> antes = await CifrasAsync(original.Id);
        antes.Should().Contain(r => r.OcorrenciaId != null && r.DadoCodigo == "RG_NUMERO");
        antes.Should().Contain(r => r.OcorrenciaId == null && r.DadoCodigo == "DOCUMENTO_IDENTIFICACAO_NUMERO");
        CifraContada cifra = new(fixture.Encryption);
        await RegravarAsync(original.Id, cifra, alterar, separarMemorias);
        List<RespostaDaInscricaoRecord> depois = await CifrasAsync(original.Id);
        ConferirCifras(antes, depois, alterar, separarMemorias);
        cifra.Chamadas.Should().Be(separarMemorias ? antes.Count : alterar ? 1 : 0);
    }

    private async Task<Inscricao> PrepararAsync()
    {
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        Salvar(inscricao, "documento inicial");
        await _cenario.GravarAsync(inscricao);
        return inscricao;
    }

    private static void Salvar(Inscricao inscricao, string documento)
    {
        PreenchimentoDoCandidato preenchimento = PreenchimentoDoCandidato.ParaValidacao(
            OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(("RG_NUMERO", "rg ficticio"),
                ("DOCUMENTO_IDENTIFICACAO_NUMERO", documento)), Familia("pessoa-1"), []);
        inscricao.Salvar(preenchimento, Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
    }

    private async Task RegravarAsync(Guid id, CifraContada cifra, bool alterar, bool separarMemorias)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        RespostasCifradasLidas memoria = new();
        ConsultasDaInscricaoDoDono consultas = RepositoriosDaInscricaoDeTeste.Consultas(db, fixture, cifra, memoria);
        InscricaoRepository repositorio = RepositoriosDaInscricaoDeTeste.Inscricoes(db, fixture, cifra,
            cifrasLidas: separarMemorias ? new RespostasCifradasLidas() : memoria);
        Inscricao? inscricao = await consultas.ObterPorIdECpfEContaAsync(id, PersonasDeTeste.FernandaDrumond, "conta-1");
        inscricao.Should().NotBeNull();
        if (alterar) Salvar(inscricao!, "documento alterado");
        await repositorio.AtualizarAsync(inscricao!);
        await db.SaveChangesAsync();
    }

    private async Task<List<RespostaDaInscricaoRecord>> CifrasAsync(Guid id)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        return await db.Set<RespostaDaInscricaoRecord>().AsNoTracking()
            .Where(r => r.InscricaoId == id && r.ValorCifrado != null).ToListAsync();
    }

    private static void ConferirCifras(List<RespostaDaInscricaoRecord> antes, List<RespostaDaInscricaoRecord> depois, bool alterar, bool separar)
    {
        depois.Select(r => r.Id).Should().BeEquivalentTo(antes.Select(r => r.Id));
        foreach (RespostaDaInscricaoRecord anterior in antes)
        {
            RespostaDaInscricaoRecord atual = depois.Single(r => r.Id == anterior.Id);
            bool mudou = separar || (alterar && anterior.OcorrenciaId == null && anterior.DadoCodigo == "DOCUMENTO_IDENTIFICACAO_NUMERO");
            if (mudou) atual.ValorCifrado.Should().NotEqual(anterior.ValorCifrado!);
            else atual.ValorCifrado.Should().Equal(anterior.ValorCifrado!);
        }
    }

    private sealed class CifraContada(IUniPlusEncryptionService interna) : IUniPlusEncryptionService
    {
        public int Chamadas { get; private set; }

        public Task<byte[]> EncryptAsync(string keyName, byte[] plaintext, CancellationToken cancellationToken = default)
        {
            Chamadas++;
            return interna.EncryptAsync(keyName, plaintext, cancellationToken);
        }

        public Task<byte[]> DecryptAsync(string keyName, byte[] ciphertext, CancellationToken cancellationToken = default) =>
            interna.DecryptAsync(keyName, ciphertext, cancellationToken);
    }
}
