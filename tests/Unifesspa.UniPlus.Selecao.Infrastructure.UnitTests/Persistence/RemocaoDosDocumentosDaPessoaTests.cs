namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Update;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RemocaoDosDocumentosDaPessoaTests
{
    private static readonly DateTimeOffset Agora = DateTimeOffset.UnixEpoch;
    private readonly TimeProvider _relogio = new RelogioFixo();

    [Fact]
    public async Task Remover_PessoaComDocumentos_ApagaArquivosEDocumentosAntesDaPessoa()
    {
        using MonolitoDbContext contexto = CriarContexto();
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = Pessoa();
        ApresentacaoDeDocumento documento = Documento(pessoa);
        ArquivoDaApresentacao arquivo = Arquivo(documento);
        contexto.AttachRange(pessoa, documento, arquivo);
        await new RemocaoDosDocumentosDaPessoa(contexto, Substitute.For<IDocumentoDaInscricaoRepository>()).RemoverAsync([documento], [arquivo], Agora, CancellationToken.None);
        contexto.Remove(pessoa);
        IUpdateAdapter adaptador = contexto.GetService<IUpdateAdapterFactory>().Create();
        IEnumerable<ModificationCommandBatch> comandos = contexto.GetService<ICommandBatchPreparer>().BatchCommands(adaptador.GetEntriesToSave(), adaptador);
        comandos.SelectMany(c => c.ModificationCommands).Select(c => c.TableName)
            .Should().Equal("arquivos_da_apresentacao", "apresentacoes_de_documento", "grupos_da_inscricao");
    }

    [Theory]
    [InlineData(SituacaoDoArquivoDoCandidato.Verificado)]
    [InlineData(SituacaoDoArquivoDoCandidato.EmVerificacao)]
    [InlineData(SituacaoDoArquivoDoCandidato.Pendente)]
    public async Task Remover_Arquivo_AgendaLimpezaConformeSituacao(SituacaoDoArquivoDoCandidato situacao)
    {
        using MonolitoDbContext contexto = CriarContexto();
        ApresentacaoDeDocumento documento = Documento(Pessoa());
        ArquivoDaApresentacao arquivo = Arquivo(documento, situacao);
        contexto.AttachRange(documento, arquivo);
        IDocumentoDaInscricaoRepository repositorio = Substitute.For<IDocumentoDaInscricaoRepository>();
        await new RemocaoDosDocumentosDaPessoa(contexto, repositorio).RemoverAsync([documento], [arquivo], Agora, CancellationToken.None);
        int chamadas = situacao == SituacaoDoArquivoDoCandidato.Pendente ? 0 : 1;
        DateTimeOffset prazo = situacao == SituacaoDoArquivoDoCandidato.Verificado ? Agora : arquivo.ExpiraEm + RemocaoDeEnviosPendentesVencidos.Tolerancia;
        await repositorio.Received(chamadas).AgendarLimpezaAsync(arquivo.ChaveDefinitivaPrevista, prazo, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Remover_ArquivoApresentado_RetiraSemAgendarLimpeza()
    {
        using MonolitoDbContext contexto = CriarContexto();
        ApresentacaoDeDocumento documento = Documento(Pessoa());
        ArquivoDaApresentacao arquivo = Arquivo(documento, SituacaoDoArquivoDoCandidato.Verificado);
        contexto.AttachRange(documento, arquivo);
        contexto.Entry(arquivo).Property(a => a.ApresentadoEm).CurrentValue = Agora;
        IDocumentoDaInscricaoRepository repositorio = Substitute.For<IDocumentoDaInscricaoRepository>();
        await new RemocaoDosDocumentosDaPessoa(contexto, repositorio).RemoverAsync([documento], [arquivo], Agora, CancellationToken.None);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoCandidato.Retirado);
        contexto.Entry(arquivo).State.Should().Be(EntityState.Modified);
        contexto.Entry(documento).State.Should().Be(EntityState.Deleted);
        await repositorio.DidNotReceiveWithAnyArgs().AgendarLimpezaAsync(default!, default, default);
    }

    [Fact]
    public void DocumentosDaPessoa_OutrasPessoasInscricoesOuGrupos_PreservaDocumentos()
    {
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = Pessoa();
        ApresentacaoDeDocumento certo = Documento(pessoa);
        OcorrenciaDeGrupoDaInscricaoRecord outra = Pessoa();
        outra.InscricaoId = pessoa.InscricaoId;
        outra.MembroId = "pessoa-2";
        ApresentacaoDeDocumento deOutraPessoa = Documento(outra);
        ApresentacaoDeDocumento deOutraInscricao = Documento(Pessoa());
        outra.GrupoCodigo = "OUTRO";
        ApresentacaoDeDocumento deOutroGrupo = Documento(outra);
        RemocaoDosDocumentosDaPessoa.DocumentosDaPessoa(new[] { certo, deOutraPessoa, deOutraInscricao, deOutroGrupo }.AsQueryable(), pessoa)
            .Should().Equal(certo);
    }

    [Fact]
    public void DocumentosDaPessoa_DocumentoDoRecurso_Seleciona()
    {
        using MonolitoDbContext contexto = CriarContexto();
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = Pessoa();
        ApresentacaoDeDocumento documento = Documento(pessoa);
        contexto.Entry(documento).Property(d => d.RecursoId).CurrentValue = Guid.NewGuid();
        RemocaoDosDocumentosDaPessoa.DocumentosDaPessoa(new[] { documento }.AsQueryable(), pessoa).Should().Equal(documento);
    }

    private ArquivoDaApresentacao Arquivo(ApresentacaoDeDocumento documento, SituacaoDoArquivoDoCandidato situacao = SituacaoDoArquivoDoCandidato.Pendente)
    {
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), documento.InscricaoId,
            Exigencia(), "application/pdf", 1024, _relogio, TimeSpan.FromMinutes(15)).Value!;
        if (situacao != SituacaoDoArquivoDoCandidato.Pendente) arquivo.Confirmar("etag", _relogio);
        if (situacao == SituacaoDoArquivoDoCandidato.Verificado) arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
        return arquivo;
    }

    private static ApresentacaoDeDocumento Documento(OcorrenciaDeGrupoDaInscricaoRecord pessoa) =>
        ApresentacaoDeDocumento.Criar(pessoa.InscricaoId, pessoa.PreenchimentoId, Exigencia(), pessoa.GrupoCodigo, pessoa.MembroId).Value!;

    private static DocumentoExigido Exigencia() => DocumentoExigidoDeTeste.Novo().ComTipo("DOC", "Documento", "CAT").Criar().Value!;

    private static OcorrenciaDeGrupoDaInscricaoRecord Pessoa() => new()
    {
        Id = Guid.NewGuid(),
        InscricaoId = Guid.NewGuid(),
        PreenchimentoId = Guid.NewGuid(),
        GrupoCodigo = "FAMILIA",
        MembroId = "pessoa-1",
    };

    private static MonolitoDbContext CriarContexto() => new(new DbContextOptionsBuilder<MonolitoDbContext>()
        .UseNpgsql("Host=sem-conexao;Database=modelo").Options);

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
