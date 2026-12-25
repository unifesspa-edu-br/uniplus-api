namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Publica e divulga o processo com os repositórios de produção, e grava e divulga a retificação que o sucede.</summary>
internal static class PublicacaoDoProcessoDeTeste
{
    private static readonly DateTimeOffset InstantePadrao = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly SnapshotPublicacaoCanonicalizer Canonicalizer = new();

    /// <summary>O congelamento do processo como a publicação o faz, com os valores selecionáveis do conjunto básico e os dos campos.</summary>
    private static SnapshotCanonico CongelarProcesso(
        ProcessoSeletivo processo,
        DadosEdital dados,
        string hash64,
        IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>? valoresDosCampos,
        RetificacaoDoEdital? retificacao = null,
        IReadOnlyDictionary<string, DadoDerivadoCongelado>? dadosCalculados = null,
        CatalogoDosDadosCitados? catalogo = null)
    {
        Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valoresDoConjuntoBasico = ValoresDoConjuntoBasico();
        foreach ((string campo, IReadOnlyList<ValorDominioDeclaradoCongelado>? valores) in valoresDosCampos ?? new Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>())
        {
            valoresDoConjuntoBasico[campo] = valores;
        }

        AcrescentarOpcoesDoProcesso(processo, valoresDoConjuntoBasico);
        return Canonicalizer.Canonicalizar(
            new EntradaCanonicalizacao(processo, dados, hash64, FusoInstitucional.ZoneId, Retificacao: retificacao, Conformidade: null, DadosDeCatalogo: new DadosDeCatalogoDaConfiguracaoPublicada(ValoresSelecionaveisCongelados: valoresDoConjuntoBasico, TiposDeAtoCongelados: TiposDeAtoCongeladosDeTeste.Dos(processo), DadosDerivadosCongelados: dadosCalculados ?? DadosDerivadosCongeladosDeTeste.Padrao, CalendarioDiasUteis: ExemploDeProcessoSeletivoDadosDoEdital.CalendarioRico()))
            {
                // Como a publicação faz: o formulário dono de cada dado calculado é resolvido antes de congelar.
                DonosDosDadosCalculados = FormulariosDonosDosDadosCalculados.Resolver(processo.Declaracao(), CadastrosDeTeste.Para(processo)),
                DatasDeReferenciaDosDados = catalogo is null ? null : DatasDeReferencia(processo, catalogo),
            });
    }

    // Só o cenário que declara o catálogo dos dados sabe em que fase cada um se conhece, e daí a data de referência dele.
    private static IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> DatasDeReferencia(ProcessoSeletivo processo, CatalogoDosDadosCitados catalogo) =>
        DatasDeReferenciaDosDados.ResolverEmMontagem(processo.Declaracao(), catalogo, TimeZoneInfo.FindSystemTimeZoneById(FusoInstitucional.ZoneId));

    // Cada dado de seleção do conjunto básico precisa de uma entrada não vazia.
    private static Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> ValoresDoConjuntoBasico()
    {
        return CatalogoDoConjuntoBasico.ComValoresCongelados(new Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>(StringComparer.Ordinal)
        {
            ["NACIONALIDADE"] = [new ValorDominioDeclaradoCongelado("BRASILEIRA", "Nacionalidade brasileira.", 0)],
            ["ESTADO_CIVIL"] = [new ValorDominioDeclaradoCongelado("SOLTEIRO", "Solteiro(a).", 0)],
            ["SEXO"] = [new ValorDominioDeclaradoCongelado("FEMININO", "Feminino.", 0)],
            ["SEXO_CIVIL"] = [new ValorDominioDeclaradoCongelado("FEMININO", "Feminino.", 0)],
            ["IDENTIDADE_GENERO"] = [new ValorDominioDeclaradoCongelado("PREFIRO_NAO_INFORMAR", "Prefiro não informar.", 0)],
            ["ORIENTACAO_SEXUAL"] = [new ValorDominioDeclaradoCongelado("PREFIRO_NAO_INFORMAR", "Prefiro não informar.", 0)],
            ["COR_RACA"] = [new ValorDominioDeclaradoCongelado("NAO_DECLARADO", "Prefere não declarar.", 0)],
            ["TIPO_ENDERECO"] = [new ValorDominioDeclaradoCongelado("URBANO", "Endereço urbano.", 0)],
            ["RG_ORGAO_EMISSOR"] = [new ValorDominioDeclaradoCongelado("SSP", "Secretaria de Segurança Pública (SSP)", 0)],
            ["RG_UF"] = [new ValorDominioDeclaradoCongelado("PA", "Pará.", 0)],
            ["NATURALIDADE_UF"] = [new ValorDominioDeclaradoCongelado("PA", "Pará.", 0)],
        });
    }

    private static void AcrescentarOpcoesDoProcesso(
        ProcessoSeletivo processo, Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> valoresDoConjuntoBasico)
    {
        // O campo cujas opções o processo oferta congela essas opções, pela mesma leitura que o
        // resolvedor da publicação usa.
        foreach (DadoColetado campo in processo.Campos.Where(static c => OpcoesDoProcessoPorDado.OrigemDasOpcoes(c) == OrigemValoresColeta.OpcoesDoProcesso))
        {
            valoresDoConjuntoBasico[campo.DadoCodigo] = [.. processo.OpcoesDoProcesso(campo.DadoCodigo)
                .Select(static o => new ValorDominioDeclaradoCongelado(o.Codigo, o.Rotulo, o.Ordem))];
        }
    }

    /// <summary>Publica e divulga o processo com os repositórios de produção, no mesmo <paramref name="db"/>.</summary>
    internal static async Task<(Guid ProcessoId, DadosEdital Dados)> PublicarEDivulgarAsync(
        UniPlusDbContext db,
        ProcessoSeletivo processo,
        IReadOnlyDictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?>? valoresDosCampos = null,
        bool processoJaGravado = false,
        TimeProvider? relogio = null,
        CatalogoDosDadosCitados? catalogo = null,
        IReadOnlyDictionary<string, DadoDerivadoCongelado>? dadosCalculados = null)
    {
        DeclararRecurso(processo);
        DeclararPublicoEBancas(processo);
        await AdicionarSeNovoAsync(db, processo, processoJaGravado);
        await db.SaveChangesAsync();

        DadosEdital dados = DadosDoEdital();
        SnapshotCanonico congelado = CongelarProcesso(processo, dados, HashDoDocumento, valoresDosCampos, dadosCalculados: dadosCalculados, catalogo: catalogo);
        VersaoConfiguracao versao = await PublicarAsync(db, processo, dados, congelado, HashDoDocumento, relogio ?? new RelogioFixo(InstantePadrao), catalogo);
        ProcessoSeletivoRepository processoRepository = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        await processoRepository.AdicionarVersaoConfiguracaoAsync(versao, CancellationToken.None);
        await DivulgarAsync(db, processo, versao, dados, HashDoDocumento, relogio);
        await db.SaveChangesAsync();

        return (processo.Id, dados);
    }

    private static void DeclararRecurso(ProcessoSeletivo processo)
    {
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        if (!processo.Formularios.Any(f => f.Codigo.Valor == "RECURSO_RESULTADO"))
            FormularioDoRecursoDeTeste.Definir(processo, processo.CronogramaFases.Single(f => f.Codigo == "RESULTADO_FINAL").Id);
    }

    private static void DeclararPublicoEBancas(ProcessoSeletivo processo)
    {
        PreenchimentoFederalDeTeste.DeclararConformeDistribuicao(processo);
        foreach (EtapaProcesso etapa in processo.Etapas.Where(static etapa => etapa.CondicaoDoPublico is null))
            Cenarios.PublicoDasEtapasDeTeste.Declarar(processo, etapa);
        Cenarios.PublicoDasEtapasDeTeste.DeclararBancas(processo);
    }

    private static async Task AdicionarSeNovoAsync(UniPlusDbContext db, ProcessoSeletivo processo, bool processoJaGravado)
    {
        if (!processoJaGravado)
        {
            await db.ProcessosSeletivos.AddAsync(processo);
        }
    }

    private const string HashDoDocumento = "3333333333333333333333333333333333333333333333333333333333333333";

    internal static DadosEdital DadosDoEdital() => DadosEdital.Criar(
        "001/2026", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(-3)),
        new DateTimeOffset(2026, 1, 31, 23, 59, 59, TimeSpan.FromHours(-3)), Guid.CreateVersion7()).Value!;

    private static async Task<VersaoConfiguracao> PublicarAsync(UniPlusDbContext db, ProcessoSeletivo processo, DadosEdital dados, SnapshotCanonico congelado, string hash64, TimeProvider relogio, CatalogoDosDadosCitados? catalogo)
    {
        ContextoDeContagemDePrazos contagem = ExemploDeProcessoSeletivoDadosDoEdital.ContextoRico();
        CadastrosDaConfiguracao padrao = CadastrosDeTeste.Com(contagem, corretores: CorretoresDeTeste.DoProcesso(processo),
            motivosEscolhidos: MotivosDeDecisaoDoProcessoDeTeste.Cobrindo(processo)).ComRegrasDo(processo);
        Dictionary<string, DadoDoCatalogoParaOpcoes> dadosParaOpcoes = await DadosParaOpcoesAsync(db, processo, padrao);

        CadastrosDaConfiguracao cadastros = CadastrosComDadosParaOpcoes(padrao, dadosParaOpcoes).ComCatalogoDosDados(catalogo ?? padrao.CatalogoDosDados)
            .ComDadosDoCandidato(ComAsPerguntasDoPublico(processo, padrao.DadosDoCandidato));
        Result<VersaoConfiguracao> publicar = processo.Publicar(
            new CenarioDeCongelamento { Dados = dados, Documento = new DocumentoCongelado(congelado.Bytes, congelado.SchemaVersion, congelado.AlgoritmoHash, hash64), AtorUsuarioContaId = "integration-test-user", Contagem = contagem, Relogio = relogio },
            processo.Declaracao(), cadastros);
        publicar.IsSuccess.Should().BeTrue(publicar.Error?.Message);

        return publicar.Value!;
    }

    // A pergunta de sim ou não que decide o público de uma etapa existe no catálogo, como a pessoa a responde na inscrição.
    private static Dictionary<string, DadoDoCandidatoCitado> ComAsPerguntasDoPublico(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoDoCandidatoCitado> doCatalogo)
    {
        Dictionary<string, DadoDoCandidatoCitado> dados = new(doCatalogo, StringComparer.Ordinal);
        foreach (string pergunta in processo.Etapas.SelectMany(static etapa => etapa.CondicaoDoPublico?.NasPosicoes ?? [])
            .Where(static posicao => posicao.Condicao.Valor.ValueKind is JsonValueKind.True or JsonValueKind.False)
            .Select(static posicao => posicao.Condicao.Dado))
        {
            dados.TryAdd(pergunta, new(new DadoDoCatalogo(pergunta, pergunta, TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico,
                    OrigemDado.Declarado, "", null, EscopoDado.Candidato, true, [], true),
                new CopiaDoItemNoCatalogo(OrigemValoresColeta.Catalogo, null, "", "", "", "", null)));
        }

        return dados;
    }

    private static CadastrosDaConfiguracao CadastrosComDadosParaOpcoes(
        CadastrosDaConfiguracao padrao, Dictionary<string, DadoDoCatalogoParaOpcoes> dadosParaOpcoes) =>
        new(padrao.ContagemDePrazos, padrao.DadosDeModalidade, padrao.TiposDeAtoUnicos,
            padrao.Corretores, padrao.Protecao, padrao.MotivosEscolhidos, padrao.Historico)
        {
            DadosDoCandidato = padrao.DadosDoCandidato,
            Regras = padrao.Regras,
            MunicipiosDoGeo = padrao.MunicipiosDoGeo,
            Precedencias = padrao.Precedencias,
            NomesDasFases = padrao.NomesDasFases,
            CatalogoDosDados = padrao.CatalogoDosDados,
            DadosParaOpcoes = dadosParaOpcoes,
        };

    private static async Task<Dictionary<string, DadoDoCatalogoParaOpcoes>> DadosParaOpcoesAsync(
        UniPlusDbContext db, ProcessoSeletivo processo, CadastrosDaConfiguracao padrao)
    {
        Dictionary<string, DadoDoCatalogoParaOpcoes> dadosParaOpcoes = new(padrao.DadosParaOpcoes, StringComparer.Ordinal);
        string[] codigos = [.. processo.OpcoesDeclaradas.Select(static opcao => opcao.DadoCodigo).Distinct(StringComparer.Ordinal)];
        List<DadoCandidato> dadosDoCatalogo = await db.Set<DadoCandidato>().Where(dado => codigos.Contains(dado.Codigo)).ToListAsync();
        foreach (DadoCandidato dado in dadosDoCatalogo)
        {
            dadosParaOpcoes[dado.Codigo] = new(dado.FonteValores == FonteValoresDado.OpcoesDoProcesso,
                dado.Cardinalidade == QuantidadeDeValores.VariosValores, [], dado.Nome);
        }

        return dadosParaOpcoes;
    }

    private static async Task DivulgarAsync(UniPlusDbContext db, ProcessoSeletivo processo, VersaoConfiguracao versao, DadosEdital dados, string hash64, TimeProvider? relogio)
    {
        await new CertameDivulgadoRepository(db).AdicionarAsync(
            CertameDivulgado.Criar(processo.Id, new(versao.NumeroVersao, versao.AtoCriadorId, hash64, "1", """{"nome":"documento"}""", relogio?.GetUtcNow() ?? InstantePadrao), new FacetasDoCertameDivulgado(
                    processo.Identidade.IdentificadorLegivel!.Value.Valor, processo.Identidade.Nome!, dados.Numero, ["AC"],
                    dados.PeriodoInscricaoInicio, dados.PeriodoInscricaoFim)),
            CancellationToken.None);
    }

    private static async Task<VersaoConfiguracao> GravarRetificacaoAsync(
        UniPlusDbContext db, Guid processoId, ProcessoSeletivo retificado, DadosEdital dados, DateTimeOffset? vigenteAPartirDe = null,
        IReadOnlyDictionary<string, DadoDerivadoCongelado>? dadosCalculados = null)
    {
        string hash = new('4', 64);
        ProcessoSeletivoRepository processos = ProcessoSeletivoRepositoryDeTeste.Criar(db);
        VersaoConfiguracao anterior = (await processos.ObterVersoesAsync(processoId, CancellationToken.None)).MaxBy(static v => v.NumeroVersao)!;
        SnapshotCanonico congelado = CongelarProcesso(retificado, dados, hash, valoresDosCampos: null,
            new RetificacaoDoEdital(anterior.AtoCriadorId, "Retificação de teste", []), dadosCalculados);
        VersaoConfiguracao sucessora = VersaoConfiguracao.Suceder(
            anterior, new DocumentoCongelado(congelado.Bytes, congelado.SchemaVersion, congelado.AlgoritmoHash, hash),
            Guid.CreateVersion7(), "integration-test-user", vigenteAPartirDe ?? anterior.VigenteAPartirDe.AddSeconds(1));
        await processos.AdicionarVersaoConfiguracaoAsync(sucessora, CancellationToken.None);
        return sucessora;
    }

    private static async Task DivulgarAsync(UniPlusDbContext db, Guid processoId, VersaoConfiguracao versao)
    {
        CertameDivulgado divulgado = (await new CertameDivulgadoRepository(db).ObterParaMutacaoAsync(processoId, CancellationToken.None))!;
        divulgado.Avancar(new(versao.NumeroVersao, versao.AtoCriadorId, new string('4', 64), "1", """{"nome":"documento"}""", InstantePadrao), new FacetasDoCertameDivulgado(
                divulgado.IdentificadorLegivel, divulgado.Nome, divulgado.Numero, ["AC"], divulgado.InscricoesDe, divulgado.InscricoesAte));
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Grava a retificação como a versão que sucede a corrente e passa a vigorar no instante dado, sem divulgá-la: o processo
    /// que não passou pela divulgação também a exercita.
    /// </summary>
    internal static async Task<VersaoConfiguracao> GravarRetificacaoVigenteAPartirDeAsync(
        UniPlusDbContext db, Guid processoId, ProcessoSeletivo retificado, DadosEdital dados, DateTimeOffset vigenteAPartirDe,
        IReadOnlyDictionary<string, DadoDerivadoCongelado>? dadosCalculados = null)
    {
        VersaoConfiguracao sucessora = await GravarRetificacaoAsync(db, processoId, retificado, dados, vigenteAPartirDe, dadosCalculados);
        await db.SaveChangesAsync();
        return sucessora;
    }

    internal static async Task PublicarRetificacaoAsync(UniPlusDbContext db, Guid processoId, ProcessoSeletivo retificado, DadosEdital dados) =>
        await DivulgarAsync(db, processoId, await GravarRetificacaoAsync(db, processoId, retificado, dados));
}
