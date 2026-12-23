namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDaInscricaoGravada;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class EnvioAoDocumentoDaPessoaTests(InscricaoDbFixture fixture)
{
    private const string Grupo = "COMPOSICAO_FAMILIAR";
    private readonly CenarioDaInscricaoGravada _cenario = new(fixture);

    [Fact(DisplayName = "Envio sem apresentação usa o documento da mesma pessoa e cria outro para outra pessoa")]
    public async Task IniciarEnvio_SemApresentacao_UsaDocumentoDaPessoa()
    {
        (Inscricao inscricao, DocumentoExigido exigencia) = await PrepararInscricaoAsync();
        IniciarEnvioDeDocumentoDaInscricaoDto primeiro = await IniciarAsync(inscricao.Id, exigencia.Id, "pessoa-1");
        IniciarEnvioDeDocumentoDaInscricaoDto segundo = await IniciarAsync(inscricao.Id, exigencia.Id, "pessoa-1");
        IniciarEnvioDeDocumentoDaInscricaoDto terceiro = await IniciarAsync(inscricao.Id, exigencia.Id, "pessoa-2");
        segundo.ApresentacaoId.Should().Be(primeiro.ApresentacaoId);
        terceiro.ApresentacaoId.Should().NotBe(primeiro.ApresentacaoId);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == segundo.ArquivoId)).ApresentacaoId.Should().Be(primeiro.ApresentacaoId);
        (await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == terceiro.ArquivoId)).ApresentacaoId.Should().Be(terceiro.ApresentacaoId);
        (await db.ApresentacoesDeDocumento.CountAsync(d => d.InscricaoId == inscricao.Id)).Should().Be(2);
    }

    private async Task<(Inscricao, DocumentoExigido)> PrepararInscricaoAsync()
    {
        ProcessoSeletivo processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nameof(EnvioAoDocumentoDaPessoaTests));
        DocumentoExigido exigencia = Exigencia(processo.CronogramaFases.Single().Id);
        processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0, grupoDoFormularioParaRepeticao: Grupo).Value!]).IsSuccess.Should().BeTrue();
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo);
        Guid versao = (await ProcessoSeletivoRepositoryDeTeste.Criar(db).ObterVersoesAsync(processo.Id, CancellationToken.None)).Single().Id;
        Inscricao inscricao = NovaInscricao(PersonasDeTeste.FernandaDrumond, processo.Id, versaoFormulario: versao);
        inscricao.Salvar(PreenchimentoDoCandidato.ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null), Respostas(), Familia("pessoa-1", "pessoa-2"), []), Admitidas, PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await _cenario.GravarAsync(inscricao);
        return (inscricao, exigencia);
    }

    private static DocumentoExigido Exigencia(Guid fase) => DocumentoExigido.Criar(
        ChaveLocal.Criar("exigencia_familiar").Value!,
        new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOCUMENTO_FAMILIAR", "Documento familiar", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(fase, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []), new IndeferimentoDoDocumento(false, null, []),
            RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!), null)).Value!;

    private static void ConfigurarUrlDeEnvio(IArquivoDoCandidatoStorage storage) =>
        storage.GerarUrlUploadAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("https://armazenamento.exemplo/envio");

    private InicioDoEnvioDeDocumento Inicio(UniPlusDbContext db, IInscricaoRepository inscricoes, IProcessoSeletivoRepository processos, IArquivoDoCandidatoStorage storage) => new(new VersaoDaInscricaoResolver(processos, CenarioDeInscricaoPublicada.RegistroCodecs),
            new ContextoDaVersaoFixadaResolver(processos, CenarioDeInscricaoPublicada.RegistroCodecs), inscricoes, new DocumentoDaInscricaoRepository(db), CenarioDeInscricaoPublicada.DentroDoPeriodo,
            CenarioDeInscricaoPublicada.PermissaoParaAlterarArquivos(processos),
            new ArquivoDoPedidoDeEnvio(storage, CenarioDeInscricaoPublicada.DentroDoPeriodo,
                new DocumentoDoArquivoNovo(new DocumentoDaInscricaoRepository(db), new CorrecaoPendenteRepository(db, fixture.Encryption, CenarioDeInscricaoPublicada.DentroDoPeriodo))));

    private async Task<IniciarEnvioDeDocumentoDaInscricaoDto> IniciarAsync(Guid inscricaoId, Guid exigenciaId, string pessoa)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        InscricaoRepository inscricoes = _cenario.Repositorio(db);
        Inscricao inscricao = (await inscricoes.ObterPorIdAsync(inscricaoId))!;
        IProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        IArquivoDoCandidatoStorage storage = Substitute.For<IArquivoDoCandidatoStorage>();
        ConfigurarUrlDeEnvio(storage);
        InicioDoEnvioDeDocumento inicio = Inicio(db, inscricoes, processos, storage);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> resultado = await inicio.IniciarAsync(inscricao, await new CorrecaoPendenteRepository(db, fixture.Encryption, CenarioDeInscricaoPublicada.DentroDoPeriodo).ObterDaInscricaoAsync(inscricao.Id, CancellationToken.None),
            new IniciarEnvioDeDocumentoDaInscricaoCommand(inscricao.ProcessoSeletivoId, exigenciaId, pessoa, null, "application/pdf", 1024), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await db.SaveChangesAsync();
        return resultado.Value!;
    }
}
