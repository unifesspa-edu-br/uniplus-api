namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Os cadastros que o documento do processo cita, tirados do próprio processo: cada cadastro devolve o que o processo copiou dele, para
/// que a leitura do documento encontre tudo o que a tela encontrou. Nada é descrito à parte do processo.
/// </summary>
internal static class CadastrosCitadosDoProcessoDeTeste
{
    private static readonly DateTimeOffset LidoEm = new(2026, 11, 17, 12, 0, 0, TimeSpan.Zero);

    internal static CadastrosCitadosNoDocumento Para(ProcessoSeletivo processo, IReadOnlyList<MotivoEscolhidoComOrigem> motivosEscolhidos)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(motivosEscolhidos);

        return Montar(processo, processo.Declaracao(), motivosEscolhidos);
    }

    private static CadastrosCitadosNoDocumento Montar(ProcessoSeletivo processo, ConfiguracaoDeclarada declarada, IReadOnlyList<MotivoEscolhidoComOrigem> motivosEscolhidos) =>
        new(LidoEm, MotivosDoCatalogo(motivosEscolhidos))
        {
            Unidades = Unidades(processo, declarada),
            TiposDeProcesso = new Dictionary<string, TipoProcessoSnapshot> { [processo.Identidade.TipoProcesso!.Codigo] = processo.Identidade.TipoProcesso },
            TiposFase = declarada.Cronograma.CronogramaFases.DistinctBy(static fase => fase.Codigo).ToDictionary(static fase => fase.Codigo, TipoFase),
            TiposDeBanca = TiposDeBanca(declarada),
            TiposDeEtapa = declarada.Avaliacao.Etapas.DistinctBy(static etapa => etapa.TipoEtapa.Codigo).ToDictionary(static etapa => etapa.TipoEtapa.Codigo, static etapa => etapa.TipoEtapa),
            Localidades = new Dictionary<string, LocalidadeRegente> { [processo.Localidade!.CodigoIbge] = processo.Localidade },
            Catalogo = Catalogo(processo, declarada),
            VagasEExigencias = Vagas(declarada),
        };

    private static CadastrosDoCatalogoCitados Catalogo(ProcessoSeletivo processo, ConfiguracaoDeclarada declarada) => new()
    {
        Regras = ReferenciasDeRegraDaConfiguracao.De(declarada).DistinctBy(static r => (r.Regra.Codigo, r.Regra.Versao))
            .ToDictionary(static r => (r.Regra.Codigo, r.Regra.Versao), static r => RegraDoCatalogo(r.Regra)),
        TiposDeAto = new HashSet<string>(TiposDeAtoCongeladosDeTeste.Dos(processo).Keys, StringComparer.Ordinal),
        DadosDoCandidato = DadosDoCandidato(declarada),
    };

    private static CadastrosDasVagasEDasExigenciasCitados Vagas(ConfiguracaoDeclarada declarada) => new()
    {
        CondicoesDeAtendimento = (declarada.Vagas.AtendimentoEspecializado?.Condicoes ?? []).ToDictionary(
            static condicao => condicao.CondicaoCodigo, static condicao => new OpcaoDeAtendimentoCitada(condicao.CondicaoOrigemId, condicao.CondicaoCodigo, condicao.CondicaoNome)),
        TiposDeDeficiencia = (declarada.Vagas.AtendimentoEspecializado?.TiposDeficiencia ?? []).ToDictionary(
            static tipo => tipo.TipoDeficienciaCodigo, static tipo => new OpcaoDeAtendimentoCitada(tipo.TipoDeficienciaOrigemId, tipo.TipoDeficienciaCodigo, tipo.TipoDeficienciaNome)),
        RecursosDeAcessibilidade = (declarada.Vagas.AtendimentoEspecializado?.Recursos ?? []).ToDictionary(
            static recurso => recurso.RecursoCodigo, static recurso => new OpcaoDeAtendimentoCitada(recurso.RecursoOrigemId, recurso.RecursoCodigo, recurso.RecursoNome)),
        OfertasDeCurso = declarada.Vagas.DistribuicaoVagas.ToDictionary(static oferta => oferta.OfertaCurso!.Codigo, OfertaDeCurso),
        Modalidades = declarada.Vagas.DistribuicaoVagas.SelectMany(static oferta => oferta.Modalidades).DistinctBy(static m => m.Codigo)
            .ToDictionary(static m => m.Codigo, ModalidadeNoCadastro),
    };

    private static Dictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> MotivosDoCatalogo(IReadOnlyList<MotivoEscolhidoComOrigem> escolha) =>
        escolha.Select(static motivo => motivo.Origem!).ToDictionary(
            static origem => (origem.Tipo.Codigo(), origem.Codigo.Valor),
            static origem => new MotivoDoCatalogoCitado(origem.Id, origem.Tipo, origem.Codigo.Valor, origem.Descricao, origem.Subclassificacao, origem.Sentido, origem.Ativo));

    private static Dictionary<string, UnidadeCitada> Unidades(ProcessoSeletivo processo, ConfiguracaoDeclarada declarada)
    {
        Dictionary<string, UnidadeCitada> unidades = new(StringComparer.Ordinal)
        {
            [processo.Identidade.UnidadeAdministradora!.Codigo] = new(processo.UnidadeAdministradoraOrigemId, processo.Identidade.UnidadeAdministradora),
        };
        foreach (UnidadeResponsavelSnapshot responsavel in declarada.Cronograma.CronogramaFases.Select(static fase => fase.UnidadeResponsavel).OfType<UnidadeResponsavelSnapshot>())
        {
            unidades.TryAdd(responsavel.Codigo, new(
                responsavel.OrigemId, UnidadeAdministradoraSnapshot.Criar(responsavel.Sigla, responsavel.Codigo, responsavel.Codigo.ToLowerInvariant(), responsavel.Nome, "ADMINISTRATIVA").Value!));
        }

        return unidades;
    }

    private static OrigemDoTipoDeFase TipoFase(FaseCronograma fase) => new(
        fase.TipoFaseOrigemId, fase.Codigo, fase.OrigemData, fase.AgrupaEtapas, fase.PermitePedidoDeReenvio, fase.ColetaInscricao, fase.ColetaSolicitacaoIsencao, fase.OrganizadaEmChamadas)
    {
        Nome = fase.TipoFaseNome,
    };

    private static Dictionary<string, TipoDeBancaCopiado> TiposDeBanca(ConfiguracaoDeclarada declarada) =>
        declarada.Cronograma.CronogramaFases.SelectMany(static fase => fase.BancasRequeridas.Select(static banca => banca.Tipo))
            .Concat(declarada.Avaliacao.Etapas.SelectMany(static etapa => etapa.Bancas.Select(static banca => banca.Tipo)))
            .DistinctBy(static tipo => tipo.Codigo)
            .ToDictionary(static tipo => tipo.Codigo.Codigo(), StringComparer.Ordinal);

    private static RegraDoCatalogoCitada RegraDoCatalogo(ReferenciaRegra referencia)
    {
        if (referencia.Codigo == RegrasDoPreenchimentoDeTeste.Ocupacao.Codigo || referencia.Codigo == RegrasDoPreenchimentoDeTeste.Quadro.Codigo
            || RegrasDoPreenchimentoDeTeste.EhGerada(referencia.Codigo))
        {
            return RegrasDoPreenchimentoDeTeste.Citada(referencia);
        }

        RegraCatalogoSeedItem regra = RegraCatalogoSeed.Itens.Single(item => item.Codigo == referencia.Codigo && item.Versao == referencia.Versao);
        using JsonDocument declaracao = JsonDocument.Parse(regra.DeclaracaoDaRegraJson);

        return new(regra.Tipo, referencia, declaracao.RootElement.Clone());
    }

    private static Dictionary<string, DadoDoCandidatoCitado> DadosDoCandidato(ConfiguracaoDeclarada declarada)
    {
        Dictionary<string, DadoDoCandidatoCitado> dados = CatalogoDoConjuntoBasico.Dados
            .Where(dado => declarada.Coleta.Campos.Any(campo => campo.DadoCodigo == dado.Codigo))
            .ToDictionary(static dado => dado.Codigo, static dado => new DadoDoCandidatoCitado(VocabularioDeDados.ParaRegras(dado), VocabularioDeDados.CopiaNoCatalogo(dado)), StringComparer.Ordinal);
        dados.TryAdd("MODALIDADE", ColetaLidaDeTeste.Dado("MODALIDADE", TipoDoDado.Texto));
        return dados;
    }

    private static OfertaDeCursoCitada OfertaDeCurso(ConfiguracaoDistribuicaoVagas oferta) => new(
        oferta.OfertaCursoOrigemId, oferta.OfertaCurso!.Codigo, oferta.OfertaCurso.CursoNome, oferta.OfertaCurso.CursoGrau, oferta.OfertaCurso.UnidadeOfertanteNome,
        oferta.OfertaCurso.CidadeDoLocalDeOferta, oferta.OfertaCurso.RegimeDeTurno, oferta.OfertaCurso.Turnos, null, oferta.GrupoAreaEnem?.Codigo, oferta.GrupoAreaEnem?.Rotulo);

    private static ModalidadeNoCadastro ModalidadeNoCadastro(ModalidadeSelecionada modalidade) => Identificada(modalidade) with
    {
        ComposicaoOrigemCodigo = modalidade.ComposicaoOrigemCodigo,
        RegraRemanejamento = modalidade.RegraRemanejamento,
        RemanejamentoDestino = modalidade.RemanejamentoDestino,
        RemanejamentoPar = modalidade.RemanejamentoPar,
        RemanejamentoFallback = modalidade.RemanejamentoFallback,
        AcaoQuandoIndeferido = modalidade.AcaoQuandoIndeferido,
    };

    private static ModalidadeNoCadastro Identificada(ModalidadeSelecionada modalidade) => new()
    {
        Id = modalidade.ModalidadeOrigemId,
        Codigo = modalidade.Codigo,
        Nome = modalidade.Nome,
        Descricao = modalidade.Descricao,
        NaturezaLegal = modalidade.NaturezaLegal,
        ComposicaoVagas = modalidade.ComposicaoVagas,
        RegraDeAplicabilidade = modalidade.RegraDeAplicabilidade,
        BaseLegal = modalidade.BaseLegal,
    };
}
