namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.PareceresDaClassificacao;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Um processo publicado em que uma etapa decide a classificação e tem a banca que a avalia, com inscrições enviadas, cálculos registrados
/// para o resultado da etapa e um motivo de cada sentido oferecido nela.
/// </summary>
internal sealed class CenarioDoParecerSobreOCalculo(UniPlusDbContext contexto) : IAsyncDisposable
{
    internal const int Eliminada = 5;

    private int _calculos;

    internal UniPlusDbContext Contexto { get; } = contexto;
    internal Guid ProcessoId { get; private init; }
    internal Guid VersaoId { get; private init; }
    internal Guid FaseId { get; private init; }
    internal Guid EtapaId { get; private init; }
    internal Guid ProdutoId { get; private init; }
    internal Guid CursoId { get; private init; }
    internal Guid BancaId { get; private init; }
    internal Guid MotivoFavoravel { get; private set; }
    internal Guid MotivoDesfavoravel { get; private set; }
    internal string Item => $"etapa:{EtapaId:D}|RESULTADO_CLASSIFICACAO|PRELIMINAR";

    internal static async Task<CenarioDoParecerSobreOCalculo> CriarAsync(Func<UniPlusDbContext> criarContexto, DateTimeOffset? inicioDaFase = null)
    {
        ProcessoSeletivo processo = ProcessoComABancaDaClassificacao(inicioDaFase);
        ProcessoSeletivoPublicacaoSeeder.Resultado publicado = await ProcessoSeletivoPublicacaoSeeder.PublicarAsync(criarContexto, processo);
        CenarioDoParecerSobreOCalculo cenario = new(criarContexto())
        {
            ProcessoId = publicado.ProcessoId,
            VersaoId = publicado.VersaoId,
            FaseId = processo.CronogramaFases.Single().Id,
            EtapaId = processo.Etapas.Single().Id,
            ProdutoId = processo.Etapas.Single().Produtos.Single(static produto => produto.Papel == PapelDaPublicacaoPrevista.Preliminar).Id,
            CursoId = processo.DistribuicaoVagas.Single().OfertaCursoOrigemId,
            BancaId = processo.Etapas.Single().Bancas.Single().Id,
        };
        await cenario.OferecerMotivosAsync();
        return cenario;
    }

    private static ProcessoSeletivo ProcessoComABancaDaClassificacao(DateTimeOffset? inicioDaFase)
    {
        ProcessoSeletivo processo = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme("Parecer sobre a classificação", inicioDaFase);
        EtapaProcesso etapa = processo.Etapas.Single();
        etapa.DefinirTiposDeDecisao([TipoMotivoDeDecisao.Classificacao.Codigo()]).IsSuccess.Should().BeTrue();
        etapa.DefinirProdutos([ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Preliminar),
            ProdutoDaEtapa.Criar("RESULTADO_CLASSIFICACAO", PapelDaPublicacaoPrevista.Definitivo)]).IsSuccess.Should().BeTrue();
        etapa.DefinirBancas([BancasDeTeste.DaEtapa(TipoDeBanca.AvaliadoraDaClassificacao)]);
        Result definicao = processo.DefinirEtapas([etapa], new([]));
        definicao.IsSuccess.Should().BeTrue(definicao.Error?.Message);
        PublicoDasEtapasDeTeste.DeclararBancas(processo);
        DefinirRegrasDeEliminacao(processo, etapa.Id);
        return processo;
    }

    // As posições são as das duas regras que o cálculo de teste diz terem eliminado as pessoas.
    private static void DefinirRegrasDeEliminacao(ProcessoSeletivo processo, Guid etapaId)
    {
        Result definicao = processo.DefinirClassificacao(ConfiguracaoClassificacao.Criar(new DeclaracaoDaClassificacao
        {
            RegraCalculo = ProcessoSeletivoPublicacaoSeeder.Regra(RegraDeCalculoDaNota.MediaPonderada.Codigo()),
            RegraArredondamento = ProcessoSeletivoPublicacaoSeeder.Regra(RegraDeArredondamentoDaNota.Truncar.Codigo()),
            CasasArredondamento = 2,
            EscalaNotaFinal = 100m,
            RegraOrdemAlocacao = ProcessoSeletivoPublicacaoSeeder.Regra(RegraDeOrdemDeAlocacao.PrimeiraOpcaoPrioritaria.Codigo()),
            RegrasEliminacao = [Regra(new ParametrosEliminacaoPorNotaMinimaNaEtapa(etapaId, 4m)), Regra(new ParametrosEliminacaoPorAusenciaNaEtapa(etapaId))],
        }).Value!);
        definicao.IsSuccess.Should().BeTrue(definicao.Error?.Message);
    }

    private static RegraEliminacao Regra(ParametrosRegraEliminacao parametros) =>
        RegraEliminacao.Criar(ProcessoSeletivoPublicacaoSeeder.Regra(parametros.RegraCorrespondente().Codigo()), parametros).Value!;

    private async Task OferecerMotivosAsync()
    {
        MotivoFavoravel = await OferecerMotivoAsync(SentidoDoMotivo.Favoravel);
        MotivoDesfavoravel = await OferecerMotivoAsync(SentidoDoMotivo.Desfavoravel);
    }

    private async Task<Guid> OferecerMotivoAsync(SentidoDoMotivo sentido)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.Classificacao.Codigo(),
            $"PARECER_{Guid.NewGuid():N}".ToUpperInvariant(), "Condições do edital conferidas pela banca", null, sentido)).Value!;
        Contexto.MotivosDeDecisao.Add(motivo);
        await Contexto.SaveChangesAsync();
        await Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.motivos_de_decisao_do_processo (id, processo_seletivo_id, motivo_de_decisao_origem_id, tipo, codigo, descricao,
                subclassificacao, sentido, etapa_processo_id, versao_do_edital_de_entrada, created_at)
            SELECT gen_random_uuid(), {ProcessoId}, id, tipo, codigo, descricao, subclassificacao, sentido, {EtapaId}, 1, now()
            FROM selecao.motivos_de_decisao WHERE id = {motivo.Id}
            """);
        return motivo.Id;
    }

    /// <summary>Inscrições enviadas, concorrendo na ampla concorrência.</summary>
    internal async Task<Guid[]> InscreverAsync(int quantidade)
    {
        InscricaoRecord[] inscricoes = [.. Enumerable.Range(0, quantidade)
            .Select(_ => ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio))];
        Contexto.Inscricoes.AddRange(inscricoes);
        await Contexto.SaveChangesAsync();
        Contexto.ChangeTracker.Clear();
        Guid[] ids = [.. inscricoes.Select(static inscricao => inscricao.Id)];
        await ComprovarAsync(ids);
        return ids;
    }

    private async Task ComprovarAsync(Guid[] ids)
    {
        string modalidades = JsonSerializer.Serialize(new[] { new ModalidadeDeConcorrencia("AC", "Ampla concorrência", 1) });
        await Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.comprovantes_inscricao
                (id, inscricao_id, numero_inscricao, instante, hash_integridade, respostas, derivados, grupos, aceites, documentos, modalidades)
            SELECT gen_random_uuid(), id, numero_inscricao, now(), repeat('a', 64),
                jsonb_build_object(), jsonb_build_object(), jsonb_build_object(), jsonb_build_array(), jsonb_build_array(), {modalidades}::jsonb
            FROM selecao.inscricoes WHERE id = ANY({ids})
            """);
    }

    /// <summary>
    /// Registra o cálculo seguinte do resultado da etapa: as cinco primeiras pessoas têm resultado favorável e as outras foram eliminadas
    /// pelas mesmas causas, menos as últimas, eliminadas só pela nota da Redação.
    /// </summary>
    internal async Task<CalculoDaClassificacao> CalcularAsync(Guid[] inscricoes, int soPelaRedacao = 0, int ciclo = 1)
    {
        CalculoDaClassificacao calculo = CalculoDaClassificacao.Registrar(OcorrenciaDoItemDoEdital.Criar(ProcessoId, Item, ciclo), ++_calculos,
            new(VersaoId, EtapaId, new string('b', 64)), ResultadosDaClassificacaoDeTeste.ComMaisEliminadas(inscricoes, soPelaRedacao, CursoId),
            new("conta-ficticia", "Servidora de Teste", CenarioDeDesignacaoParaAutorizacao.Inicio));
        new CalculosDaClassificacaoRepository(Contexto).Adicionar(calculo);
        await Contexto.SaveChangesAsync();
        Contexto.ChangeTracker.Clear();
        return calculo;
    }

    /// <summary>Grava um parecer direto no banco, com o motivo do sentido que o cálculo deu à pessoa.</summary>
    internal async Task<ParecerDaClassificacao> DarParecerAsync(
        CalculoDaClassificacao calculo, Guid inscricao, DateTimeOffset instante, Guid? substituiId = null, string[]? itens = null, byte[]? cifra = null)
    {
        SituacaoDaPessoaNoCalculo pessoa = SituacaoDaPessoaNoCalculo.DasPessoas(calculo, [inscricao]).Single();
        ConteudoDoParecerDaClassificacao conteudo = new(pessoa.Sentido == SentidoDoMotivo.Favoravel ? MotivoFavoravel : MotivoDesfavoravel,
            ItensDoEditalDescumpridos.Criar(itens, "itensDescumpridos").Value!, cifra is null ? null : TextoSensivelCifrado.Reidratar(cifra));
        ParecerDaClassificacao parecer = ParecerDaClassificacao.Registrar(
            calculo, pessoa, BancaId, conteudo, new("conta-ficticia", "Avaliadora de Teste", instante), substituiId);
        new PareceresDaClassificacaoRepository(Contexto).Adicionar(parecer);
        await Contexto.SaveChangesAsync();
        Contexto.ChangeTracker.Clear();
        return parecer;
    }

    internal Task<List<ParecerDaClassificacao>> LerPareceresAsync()
    {
        DbSet<ParecerDaClassificacao> pareceres = Contexto.PareceresDaClassificacao;
        return pareceres.AsNoTracking().Include(static parecer => parecer.ItensDescumpridos)
            .Where(parecer => parecer.ProcessoSeletivoId == ProcessoId).OrderBy(static parecer => parecer.DecididoEm).ToListAsync();
    }

    /// <summary>Grava a publicação do item do cálculo, sem a ligação do ato com o cálculo.</summary>
    internal async Task PublicarAsync(CalculoDaClassificacao calculo)
    {
        DocumentoAPublicar documento = DocumentoAPublicar.IniciarPendente(ProcessoId, FinalidadeDoDocumento.DocumentoDeAto, "lista-ficticia.pdf",
            TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        new DocumentoAPublicarConfirmadoDeTeste(documento).Confirmar(2048, new string('c', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        Contexto.Add(documento);
        Contexto.Add(AtoQuePublica(calculo, documento.Id));
        await Contexto.SaveChangesAsync();
        Contexto.ChangeTracker.Clear();
    }

    private AtoDoProcesso AtoQuePublica(CalculoDaClassificacao calculo, Guid documentoId) => AtoDoProcesso.Registrar(new NovoAtoDoProcesso(
        Guid.CreateVersion7(), ProcessoId, "RESULTADO", "Resultado", "1/2027", new DateOnly(2027, 1, 20), "Responsável fictício", "ceps", "processo",
        documentoId, [], PublicacaoDoItem: PublicacaoDoItemDoEdital.Original(
            IdentidadeDoItemDoEdital.DaChaveGravada(calculo.ItemDoEdital), calculo.CicloDoItem, null)), DateTimeOffset.UtcNow).Value!;

    public ValueTask DisposeAsync() => Contexto.DisposeAsync();
}
