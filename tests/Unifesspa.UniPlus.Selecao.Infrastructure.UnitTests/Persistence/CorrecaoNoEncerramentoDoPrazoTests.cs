namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class CorrecaoNoEncerramentoDoPrazoTests
{
    [Fact]
    public void EncerrarPrazo_CorrecaoComArquivo_MantemEntidadesIntactas()
    {
        using MonolitoDbContext contexto = new(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql("Host=sem-conexao;Database=modelo").Options);
        (CorrecaoPendenteRecord correcao, ApresentacaoDaCorrecaoPendente apresentacao, ApresentacaoDeDocumento enviado, ArquivoDaApresentacao arquivo) = Preparar(contexto);
        new DocumentosDoPreenchimento(correcao.PreenchimentoId, [enviado], [arquivo], []).EncerrarPrazo(DateTimeOffset.UnixEpoch.AddDays(1));

        ConferirCorrecao(contexto, correcao, apresentacao, arquivo);
    }

    private static void ConferirCorrecao(MonolitoDbContext contexto, CorrecaoPendenteRecord correcao,
        ApresentacaoDaCorrecaoPendente apresentacao, ArquivoDaApresentacao arquivo)
    {
        contexto.Entry(correcao).State.Should().Be(EntityState.Unchanged);
        contexto.Entry(apresentacao).State.Should().Be(EntityState.Unchanged);
        contexto.Entry(arquivo).State.Should().Be(EntityState.Unchanged);
        arquivo.ApresentacaoDaCorrecaoPendenteId.Should().Be(apresentacao.Id);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Verificado);
        arquivo.ApresentadoEm.Should().BeNull();
        correcao.ConteudoCifrado.Should().Equal(1, 2, 3);
    }

    private static (CorrecaoPendenteRecord, ApresentacaoDaCorrecaoPendente, ApresentacaoDeDocumento, ArquivoDaApresentacao) Preparar(MonolitoDbContext contexto)
    {
        Guid inscricaoId = Guid.NewGuid();
        Guid preenchimentoId = Guid.NewGuid();
        DocumentoExigido exigencia = DocumentoExigidoDeTeste.Novo().ComTipo("DOC", "Documento", "CAT").Criar().Value!;
        CorrecaoPendenteRecord correcao = new() { Id = Guid.NewGuid(), InscricaoId = inscricaoId, PreenchimentoId = preenchimentoId, ConteudoCifrado = [1, 2, 3] };
        ApresentacaoDaCorrecaoPendente apresentacao = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, exigencia, null);
        ApresentacaoDeDocumento enviado = ApresentacaoDeDocumento.Criar(inscricaoId, preenchimentoId, exigencia, null, null).Value!;
        ArquivoDaApresentacao arquivo = CriarArquivo(enviado, exigencia);
        contexto.Entry(arquivo).Property(a => a.ApresentacaoId).CurrentValue = null;
        contexto.Entry(arquivo).Property(a => a.ApresentacaoDaCorrecaoPendenteId).CurrentValue = apresentacao.Id;
        contexto.AttachRange(correcao, apresentacao, arquivo);
        return (correcao, apresentacao, enviado, arquivo);
    }

    private static ArquivoDaApresentacao CriarArquivo(ApresentacaoDeDocumento enviado, DocumentoExigido exigencia)
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(DateTimeOffset.UnixEpoch);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(enviado.Id), enviado.InscricaoId, exigencia, "application/pdf", 100, relogio, TimeSpan.FromHours(1)).Value!;
        arquivo.Confirmar("etag", relogio);
        arquivo.RegistrarVerificado(100, new string('a', 64), FormatoPermitido.Pdf);
        return arquivo;
    }
}
