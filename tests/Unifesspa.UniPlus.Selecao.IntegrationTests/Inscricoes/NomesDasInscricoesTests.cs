namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Os nomes gravados, contra o Postgres real: lidos em grupos, sem decifrar, e decifrados depois.</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class NomesDasInscricoesTests(InscricaoDbFixture fixture)
{
    [Fact(DisplayName = "O nome cifrado e o não cifrado, em grupos diferentes da consulta, voltam cada um na sua inscrição")]
    public async Task LerGravadosEDecifrar_EmGruposDiferentes_DevolveCadaNome()
    {
        Guid semCifra = await InscreverAsync(0, PersonasDeTeste.NomeFernandaDrumond);
        Guid comCifra = await InscreverAsync(1, PersonasDeTeste.NomeKevinCarvalho);
        await CifrarNomeAsync(comCifra, PersonasDeTeste.NomeKevinCarvalho);
        IEnumerable<Guid> inexistentes = Enumerable.Range(0, NomesDasInscricoes.InscricoesPorConsulta).Select(static _ => Guid.CreateVersion7());

        (IReadOnlyList<NomeGravado> lidos, IReadOnlyDictionary<Guid, string> nomes) = await LerAsync([semCifra, .. inexistentes, comCifra]);

        lidos.Select(static lido => (lido.InscricaoId, lido.Cifrado)).Should().BeEquivalentTo([(semCifra, false), (comCifra, true)]);
        nomes.Should().BeEquivalentTo(new Dictionary<Guid, string>
        {
            [semCifra] = PersonasDeTeste.NomeFernandaDrumond,
            [comCifra] = PersonasDeTeste.NomeKevinCarvalho,
        });
    }

    [Fact(DisplayName = "Duas leituras do mesmo nome cifrado dão o mesmo valor gravado")]
    public async Task LerGravados_DuasVezes_MesmoValor()
    {
        Guid inscricao = await InscreverAsync(2, PersonasDeTeste.NomeKevinCarvalho);
        await CifrarNomeAsync(inscricao, PersonasDeTeste.NomeKevinCarvalho);

        NomeGravado primeira = (await LerAsync([inscricao])).Lidos.Should().ContainSingle().Which;
        NomeGravado segunda = (await LerAsync([inscricao])).Lidos.Should().ContainSingle().Which;

        primeira.Cifrado.Should().BeTrue();
        segunda.Should().Be(primeira);
    }

    private async Task<(IReadOnlyList<NomeGravado> Lidos, IReadOnlyDictionary<Guid, string> Nomes)> LerAsync(Guid[] ids)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        NomesDasInscricoes nomes = new(contexto, new ValorGravadoDaResposta(fixture.Encryption, new RespostasCifradasLidas()));
        IReadOnlyList<NomeGravado> lidos = await nomes.LerGravadosAsync(ids);
        return (lidos, await nomes.DecifrarAsync(lidos));
    }

    private Task<Guid> InscreverAsync(int pessoa, string nome) => InscricoesDoEnemDeTeste.NovaInscricaoAsync(
        fixture, new(Guid.CreateVersion7(), PersonasDeTeste.Candidatas[pessoa], SituacaoInscricao.Enviada, Edicao: null) { Nome = nome });

    private async Task CifrarNomeAsync(Guid inscricao, string nome)
    {
        byte[] cifra = await fixture.Encryption.EncryptAsync(SelecaoEncryptionKeys.IdentificadoresAesGcm, JsonSerializer.SerializeToUtf8Bytes(nome));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        (await contexto.RespostasDaInscricao.Where(r => r.InscricaoId == inscricao && r.DadoCodigo == ConjuntoBasicoDaInscricao.Nome)
            .ExecuteUpdateAsync(s => s.SetProperty(static r => r.ValorTexto, (string?)null).SetProperty(static r => r.ValorCifrado, cifra))).Should().Be(1);
    }
}
