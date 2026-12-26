namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal sealed class CenarioDoEncerramentoDoPrazo(InscricaoDbFixture fixture)
{
    internal static readonly DateTimeOffset Fim = new(2026, 1, 31, 0, 0, 0, TimeSpan.Zero);
    private readonly CenarioDaInscricaoGravada _inscricoes = new(fixture);
    private readonly FakeTimeProvider _relogio = new(Fim.AddDays(-1));
    private ProcessoSeletivo _processo = null!;
    private DadosEdital _dados = null!;
    internal Guid InscricaoId { get; private set; }
    internal Guid PreenchimentoId { get; private set; }
    internal Guid ApresentadoId { get; private set; }
    internal Guid RemovidoId { get; private set; }
    internal Guid ForaDoComprovanteId { get; private set; }
    internal Guid RetiradoId { get; private set; }
    internal Guid CorrecaoId { get; private set; }
    internal Guid ArquivoDaCorrecaoId { get; private set; }

    internal async Task PrepararAsync()
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(CenarioDoEncerramentoDoPrazo));
        _processo = processo;
        await using (UniPlusDbContext publicacao = fixture.CreateDbContext())
            (_, _dados) = await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(publicacao, processo);
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, processo.Id);
        await _inscricoes.GravarAsync(inscricao);
        await EnviarAsync(inscricao);
        InscricaoId = inscricao.Id;
        await using UniPlusDbContext db = fixture.CreateDbContext();
        PreenchimentoDoFormularioRecord preenchimento = await db.PreenchimentosDoFormulario.SingleAsync(p => p.InscricaoId == InscricaoId);
        PreenchimentoId = preenchimento.Id;
        await GravarDocumentosAsync(db);
    }

    private async Task EnviarAsync(Inscricao inscricao)
    {
        int revisaoOriginal = inscricao.Revisao;
        CenarioDaInscricaoGravada.Enviar(inscricao, "12345678", new ConteudoDoEnvio { Instante = Fim.AddDays(-1) }).IsSuccess.Should().BeTrue();
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await _inscricoes.Repositorio(db).AtualizarAsync(inscricao, [FormularioDeTeste.CodigoDaInscricao], Fim.AddDays(-1), revisaoOriginal);
        await db.SaveChangesAsync();
    }

    private async Task GravarDocumentosAsync(UniPlusDbContext db)
    {
        DocumentoExigido exigencia = Exigencia();
        (ApresentacaoDeDocumento documento, ArquivoDaApresentacao apresentado) = CriarArquivo(exigencia);
        (ApresentacaoDeDocumento removido, ArquivoDaApresentacao arquivoRemovido) = CriarArquivo(Exigencia());
        (ApresentacaoDeDocumento retirado, ArquivoDaApresentacao arquivoRetirado) = CriarArquivo(Exigencia());
        arquivoRetirado.ApresentarNoFimDoPrazo(Fim.AddDays(-30));
        ArquivoDaApresentacao foraDoComprovante = CriarArquivoDoDocumento(documento, exigencia, 'b');
        db.ApresentacoesDeDocumento.AddRange(documento, removido, retirado);
        db.ArquivosDaApresentacao.AddRange(apresentado, arquivoRemovido, arquivoRetirado, foraDoComprovante);
        ForaDoComprovanteId = foraDoComprovante.Id;
        ApresentadoId = apresentado.Id;
        RemovidoId = arquivoRemovido.Id;
        RetiradoId = arquivoRetirado.Id;
        await GravarComprovanteAnteriorAsync(db, removido);
        await GravarCorrecaoEComprovanteAsync(db, exigencia);
    }

    private async Task GravarComprovanteAnteriorAsync(UniPlusDbContext db, ApresentacaoDeDocumento documento)
    {
        DocumentoDoComprovante item = new(documento.ExigenciaId, "LAUDO", "Laudo", true, "SATISFEITA", null, null,
            [new(new string('a', 64), 1024, "PDF")]);
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(InscricaoId, "12345678", Fim.AddDays(-2),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), CenarioDaInscricaoGravada.Respostas(), CenarioDaInscricaoGravada.SemGrupos(), []),
            CenarioDaInscricaoGravada.Respostas(), [item], ModalidadesDoEnvio.DoComprovante(null, null));
        await _inscricoes.Comprovantes(db).AdicionarComprovanteAsync(comprovante);
    }

    private async Task GravarCorrecaoEComprovanteAsync(UniPlusDbContext db, DocumentoExigido exigencia)
    {
        CorrecaoPendenteRecord correcao = new() { Id = Guid.CreateVersion7(), InscricaoId = InscricaoId, PreenchimentoId = PreenchimentoId, ConteudoCifrado = [1, 2, 3], CreatedAt = Fim.AddDays(-1) };
        ApresentacaoDaCorrecaoPendente documentoDaCorrecao = ApresentacaoDaCorrecaoPendente.Criar(correcao.Id, Exigencia(), null);
        db.CorrecoesPendentes.Add(correcao);
        db.ApresentacoesDaCorrecaoPendente.Add(documentoDaCorrecao);
        CorrecaoId = correcao.Id;
        (ApresentacaoDeDocumento temporario, ArquivoDaApresentacao arquivoDaCorrecao) = CriarArquivo(Exigencia());
        db.ApresentacoesDeDocumento.Add(temporario);
        db.ArquivosDaApresentacao.Add(arquivoDaCorrecao);
        ArquivoDaCorrecaoId = arquivoDaCorrecao.Id;
        await GravarComprovanteAsync(db, exigencia);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.arquivos_da_apresentacao SET apresentacao_id = NULL, apresentacao_correcao_id = {documentoDaCorrecao.Id} WHERE id = {ArquivoDaCorrecaoId}");
    }

    private async Task GravarComprovanteAsync(UniPlusDbContext db, DocumentoExigido exigencia)
    {
        DocumentoDoComprovante item = new(exigencia.Id, "LAUDO", "Laudo", true, "SATISFEITA", null, null, [new(new string('a', 64), 1024, "PDF")]);
        ComprovanteInscricao comprovante = ComprovanteInscricao.Emitir(InscricaoId, "12345678", Fim.AddDays(-1),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), CenarioDaInscricaoGravada.Respostas(), CenarioDaInscricaoGravada.SemGrupos(), []),
            CenarioDaInscricaoGravada.Respostas(), [item], ModalidadesDoEnvio.DoComprovante(null, null));
        await _inscricoes.Comprovantes(db).AdicionarComprovanteAsync(comprovante);
    }

    /// <summary>Um comprovante de convocação mais recente que o da inscrição e sem documentos.</summary>
    internal async Task GravarComprovanteDeConvocacaoAsync()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ComprovanteInscricao comprovante = ComprovanteInscricao.EmitirDaConvocacao(InscricaoId, "12345678", Fim.AddHours(-1),
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), CenarioDaInscricaoGravada.Respostas(), CenarioDaInscricaoGravada.SemGrupos(), []),
            CenarioDaInscricaoGravada.Respostas(), [],
            new ConvocacaoDoComprovante(Guid.CreateVersion7(), "HABILITACAO", Guid.CreateVersion7(), new("AC", "Ampla concorrência"), Vinculo: null));
        await _inscricoes.Comprovantes(db).AdicionarComprovanteAsync(comprovante);
        await db.SaveChangesAsync();
    }

    private static DocumentoExigido Exigencia() => new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(
        Guid.CreateVersion7(), "LAUDO", "Laudo", "SAUDE", ProtecaoDoDocumentoDeTeste.Pessoal)).Construir();

    private (ApresentacaoDeDocumento, ArquivoDaApresentacao) CriarArquivo(DocumentoExigido exigencia)
    {
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(InscricaoId, PreenchimentoId, exigencia, null, null).Value!;
        return (documento, CriarArquivoDoDocumento(documento, exigencia, 'a'));
    }

    private ArquivoDaApresentacao CriarArquivoDoDocumento(ApresentacaoDeDocumento documento, DocumentoExigido exigencia, char hash)
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), InscricaoId, exigencia, "application/pdf", 1024, _relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", _relogio).IsSuccess.Should().BeTrue();
        arquivo.RegistrarVerificado(1024, new string(hash, 64), FormatoPermitido.Pdf).Should().BeTrue();
        return arquivo;
    }

    /// <summary>Acrescenta à inscrição um documento de recurso cujo preenchimento também está enviado, e devolve o arquivo dele.</summary>
    internal async Task<ArquivoDaApresentacao> AcrescentarRecursoAsync()
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        PreenchimentoDoFormularioRecord enviado = await db.PreenchimentosDoFormulario.AsNoTracking().SingleAsync(p => p.Id == PreenchimentoId);
        return (await CenarioDoDocumentoDeRecurso.AcrescentarRecursoAsync(db, _processo.Id, enviado)).DoRecurso.Arquivo;
    }

    internal void DefinirAgora(DateTimeOffset agora) => _relogio.SetUtcNow(agora);

    internal async Task RetificarFimAsync(DateTimeOffset fim)
    {
        FaseCronograma fase = _processo.CronogramaFases.Single();
        Result retificacao = _processo.AplicarDocumentoDaRetificacao(new(new([new(fase.Chave.Valor, 0, fase.Inicio, fim)], []), _processo.Declaracao().Exigencias));
        retificacao.IsSuccess.Should().BeTrue(retificacao.Error?.Message);
        await using UniPlusDbContext db = fixture.CreateDbContext();
        await PublicacaoDoProcessoDeTeste.PublicarRetificacaoAsync(db, _processo.Id, _processo, _dados);
    }

    internal async Task EncerrarAsync(DateTimeOffset fim, bool disputarRevisao = false)
    {
        await using UniPlusDbContext db = fixture.CreateDbContext();
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        IInscricaoRepository inscricoes = RepositoriosDaInscricaoDeTeste.Inscricoes(db, fixture, relogio: _relogio);
        if (disputarRevisao)
            inscricoes = RepositorioQueDisputa(inscricoes);
        EncerrarPrazoDoPreenchimentoCommandHandler handler = new(new EncerramentoDoPrazoRepository(db),
            inscricoes, db, _relogio,
            FimDoPrazo(processos));
        await handler.Handle(new EncerrarPrazoDoPreenchimentoCommand(PreenchimentoId, fim), CancellationToken.None);
    }

    internal static FimDoPrazoDoPreenchimento FimDoPrazo(ProcessoSeletivoRepository processos) => new(
        new PrazoDoFormularioResolver(processos, CenarioDeInscricaoPublicada.RegistroCodecs), Substitute.For<IConvocacaoReader>(),
        processos, CenarioDeInscricaoPublicada.RegistroCodecs);

    private IInscricaoRepository RepositorioQueDisputa(IInscricaoRepository original)
    {
        IInscricaoRepository disputa = Substitute.For<IInscricaoRepository>();
        disputa.TentarAvancarRevisaoAsync(Arg.Any<Guid>(), Arg.Any<int>(), false, Arg.Any<CancellationToken>())
            .Returns(async chamada => await AvancarAntesAsync(original, chamada.ArgAt<Guid>(0), chamada.ArgAt<int>(1)));
        return disputa;
    }

    private async Task<bool> AvancarAntesAsync(IInscricaoRepository original, Guid id, int revisao)
    {
        await using UniPlusDbContext outro = fixture.CreateDbContext();
        (await _inscricoes.Repositorio(outro).TentarAvancarRevisaoAsync(id, revisao, false)).Should().BeTrue();
        return await original.TentarAvancarRevisaoAsync(id, revisao, false);
    }

}
