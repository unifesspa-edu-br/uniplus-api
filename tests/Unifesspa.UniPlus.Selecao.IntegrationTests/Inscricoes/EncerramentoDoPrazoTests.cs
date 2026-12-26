namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
[Trait("Category", "Integration")]
public sealed class EncerramentoDoPrazoTests(InscricaoDbFixture fixture)
{
    private readonly CenarioDoEncerramentoDoPrazo _cenario = new(fixture);

    [Fact(DisplayName = "Dado o prazo vencido, quando a rotina encerra, então apresenta o envio e preserva os demais arquivos")]
    public async Task Encerrar_PrazoVencido_ApresentaEPreservaOsDemaisArquivos()
    {
        await _cenario.PrepararAsync();
        _cenario.DefinirAgora(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));
        await _cenario.EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await ConferirArquivosDoComprovanteAsync(db);
        ArquivoDaApresentacao naoExigido = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.RemovidoId);
        naoExigido.ApresentadoEm.Should().BeNull();
        naoExigido.ApresentacaoId.Should().NotBeNull();
        ArquivoDaApresentacao apresentado = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.RetiradoId);
        apresentado.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        apresentado.ApresentacaoId.Should().NotBeNull();
        (await db.ArquivosAApagar.AnyAsync(a => a.ObjectKey == ArquivoDaApresentacao.ChaveDefinitivaDe(_cenario.RemovidoId))).Should().BeFalse();
        (await db.Set<HistoricoDoDocumento>().AnyAsync(h => h.InscricaoId == _cenario.InscricaoId)).Should().BeFalse();
        (await db.PreenchimentosDoFormulario.SingleAsync(p => p.Id == _cenario.PreenchimentoId)).PrazoEncerradoNoFim.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
    }

    [Fact(DisplayName = "Dado um comprovante de convocação mais recente, quando o prazo da inscrição termina, então vale o comprovante da inscrição")]
    public async Task Encerrar_ComprovanteDeConvocacaoMaisRecente_ValeODaInscricao()
    {
        await _cenario.PrepararAsync();
        await _cenario.GravarComprovanteDeConvocacaoAsync();
        _cenario.DefinirAgora(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));

        await _cenario.EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim);

        await using UniPlusDbContext db = fixture.CreateDbContext();
        await ConferirArquivosDoComprovanteAsync(db);
    }

    [Fact(DisplayName = "O encerramento do prazo da inscrição é o mesmo com um documento de recurso gravado, e não mexe nele")]
    public async Task Encerrar_ComDocumentoDeRecurso_EncerraSoAInscricao()
    {
        await _cenario.PrepararAsync();
        ArquivoDaApresentacao doRecurso = await _cenario.AcrescentarRecursoAsync();
        _cenario.DefinirAgora(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));

        await _cenario.EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim);

        await using UniPlusDbContext db = fixture.CreateDbContext();
        await ConferirArquivosDoComprovanteAsync(db);
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == doRecurso.Id)).ApresentadoEm.Should().BeNull();
        (await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == _cenario.InscricaoId && p.PrazoEncerradoNoFim != null)
            .Select(static p => p.Id).ToListAsync()).Should().Equal(_cenario.PreenchimentoId);
    }

    private async Task ConferirArquivosDoComprovanteAsync(UniPlusDbContext db)
    {
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ApresentadoId)).ApresentadoEm.Should().Be(CenarioDoEncerramentoDoPrazo.Fim);
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ForaDoComprovanteId)).ApresentadoEm.Should().BeNull();
    }

    [Fact(DisplayName = "Dado o prazo encerrado, quando a rotina roda novamente, então não grava novas alterações")]
    public async Task Encerrar_DuasVezes_NaoGravaNovamente()
    {
        await _cenario.PrepararAsync();
        _cenario.DefinirAgora(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));
        await _cenario.EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim);
        (int revisao, int historicos, int limpezas) = await ContagensAsync();
        await _cenario.EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim);
        (await ContagensAsync()).Should().Be((revisao, historicos, limpezas));
    }

    [Theory(DisplayName = "Dado prazo não vencido ou alterado, quando a rotina recebe o fim anterior, então nada é gravado")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Encerrar_PrazoAbertoOuFimDiferente_NaoGrava(bool prazoAberto)
    {
        await _cenario.PrepararAsync();
        _cenario.DefinirAgora(prazoAberto ? CenarioDoEncerramentoDoPrazo.Fim.AddMinutes(-1) : CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));
        (int revisao, int historicos, int limpezas) = await ContagensAsync();
        await _cenario.EncerrarAsync(prazoAberto ? CenarioDoEncerramentoDoPrazo.Fim : CenarioDoEncerramentoDoPrazo.Fim.AddDays(-1));
        (await ContagensAsync()).Should().Be((revisao, historicos, limpezas));
        await using UniPlusDbContext db = fixture.CreateDbContext();
        (await db.PreenchimentosDoFormulario.SingleAsync(p => p.Id == _cenario.PreenchimentoId)).PrazoEncerradoNoFim.Should().BeNull();
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ApresentadoId)).ApresentadoEm.Should().BeNull();
    }

    [Fact(DisplayName = "Dada uma correção pendente com arquivo, quando o prazo termina, então ambos continuam intactos")]
    public async Task Encerrar_ComCorrecaoPendente_PreservaCorrecaoEArquivo()
    {
        await _cenario.PrepararAsync();
        _cenario.DefinirAgora(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));
        await _cenario.EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        (await db.CorrecoesPendentes.SingleAsync(c => c.Id == _cenario.CorrecaoId)).ConteudoCifrado.Should().Equal(1, 2, 3);
        ArquivoDaApresentacao arquivo = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ArquivoDaCorrecaoId);
        arquivo.ApresentacaoDaCorrecaoPendenteId.Should().NotBeNull();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        arquivo.ApresentadoEm.Should().BeNull();
        (await db.Set<HistoricoDoDocumento>().AnyAsync(h => h.ArquivoId == arquivo.Id)).Should().BeFalse();
        (await db.ArquivosAApagar.AnyAsync(a => a.ObjectKey == arquivo.ObjectKey || a.ObjectKey == arquivo.ChaveDefinitiva)).Should().BeFalse();
    }

    [Fact]
    public async Task Encerrar_RetificacaoProrrogaPrazo_UsaNovoFim()
    {
        await _cenario.PrepararAsync();
        DateTimeOffset novoFim = CenarioDoEncerramentoDoPrazo.Fim.AddDays(2);
        await _cenario.RetificarFimAsync(novoFim);
        _cenario.DefinirAgora(novoFim.AddDays(1));
        (int revisao, int historicos, int limpezas) = await ContagensAsync();
        await _cenario.EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim);
        (await ContagensAsync()).Should().Be((revisao, historicos, limpezas));
        await ConferirNaoEncerradoAsync();
        await _cenario.EncerrarAsync(novoFim);
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        (await leitura.PreenchimentosDoFormulario.SingleAsync(p => p.Id == _cenario.PreenchimentoId)).PrazoEncerradoNoFim.Should().Be(novoFim);
        (await leitura.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ApresentadoId)).ApresentadoEm.Should().Be(novoFim);
    }

    private async Task ConferirNaoEncerradoAsync()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        (await db.PreenchimentosDoFormulario.SingleAsync(p => p.Id == _cenario.PreenchimentoId)).PrazoEncerradoNoFim.Should().BeNull();
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ApresentadoId)).ApresentadoEm.Should().BeNull();
    }

    [Fact]
    public async Task Encerrar_RevisaoAvancadaPorOutraConexao_NaoGrava()
    {
        await _cenario.PrepararAsync();
        _cenario.DefinirAgora(CenarioDoEncerramentoDoPrazo.Fim.AddDays(1));
        (int revisao, int historicos, int limpezas) = await ContagensAsync();
        await _cenario.EncerrarAsync(CenarioDoEncerramentoDoPrazo.Fim, disputarRevisao: true);
        (await ContagensAsync()).Should().Be((revisao + 1, historicos, limpezas));
        await using UniPlusDbContext db = fixture.CreateDbContext();
        (await db.PreenchimentosDoFormulario.SingleAsync(p => p.Id == _cenario.PreenchimentoId)).PrazoEncerradoNoFim.Should().BeNull();
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == _cenario.ApresentadoId)).ApresentadoEm.Should().BeNull();
    }

    private async Task<(int Revisao, int Historicos, int Limpezas)> ContagensAsync()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        int revisao = await db.Inscricoes.Where(i => i.Id == _cenario.InscricaoId).Select(i => i.Revisao).SingleAsync();
        int historicos = await db.Set<HistoricoDoDocumento>().CountAsync(h => h.InscricaoId == _cenario.InscricaoId);
        int limpezas = await db.ArquivosAApagar.CountAsync(a => a.ObjectKey == ArquivoDaApresentacao.ChaveDefinitivaDe(_cenario.RemovidoId));
        return (revisao, historicos, limpezas);
    }
}
