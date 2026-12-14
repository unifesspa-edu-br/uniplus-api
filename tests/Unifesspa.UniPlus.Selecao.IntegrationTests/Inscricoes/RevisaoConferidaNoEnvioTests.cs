namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RevisaoConferidaNoEnvioTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDeInscricaoPublicada _cenario = new(fixture);

    [Fact]
    public async Task Atualizar_RevisaoAvancadaAntesDaLeituraDoRegistro_RecusaGravacao()
    {
        ProcessoSeletivo processo = NovoProcessoDeInscricao(nameof(Atualizar_RevisaoAvancadaAntesDaLeituraDoRegistro_RecusaGravacao));
        await using UniPlusDbContext preparo = _cenario.CriarDbContext();
        (_, InscricaoDto inicio) = await _cenario.PublicarEIniciarAsync(preparo, processo, PersonasDeTeste.FernandaDrumond);
        await using UniPlusDbContext leitura = _cenario.CriarDbContext();
        Inscricao inscricao = (await _cenario.NovoRepositorioDeInscricao(leitura).ObterPorIdAsync(inicio.Id))!;
        int revisaoOriginal = inscricao.Revisao;
        inscricao.RegistrarInicioDoEnvioDeDocumento();
        await using UniPlusDbContext concorrente = _cenario.CriarDbContext();
        (await _cenario.NovoRepositorioDeInscricao(concorrente).TentarAvancarRevisaoAsync(inicio.Id, revisaoOriginal, false)).Should().BeTrue();
        await using UniPlusDbContext escrita = _cenario.CriarDbContext();
        await _cenario.NovoRepositorioDeInscricao(escrita).AtualizarAsync(inscricao, [], DateTimeOffset.UnixEpoch, revisaoOriginal);
        Func<Task> salvar = async () => await escrita.SaveChangesAsync();
        await salvar.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }
}
