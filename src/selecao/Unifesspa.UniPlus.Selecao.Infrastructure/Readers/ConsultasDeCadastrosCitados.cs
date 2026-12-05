namespace Unifesspa.UniPlus.Selecao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

internal static class ConsultasDeCadastrosCitados
{
    private static readonly Dictionary<CadastroCitadoPorProcesso, Func<UniPlusDbContext, Guid, IQueryable<Guid>>> Consultas = new()
    {
        [CadastroCitadoPorProcesso.Unidade] = Unidade,
        [CadastroCitadoPorProcesso.OfertaDeCurso] = Oferta,
        [CadastroCitadoPorProcesso.Modalidade] = Modalidade,
        [CadastroCitadoPorProcesso.TipoDeDocumento] = Documento,
        [CadastroCitadoPorProcesso.TipoDeFase] = Fase,
        [CadastroCitadoPorProcesso.BaseLegalDoFada] = Fada,
        [CadastroCitadoPorProcesso.ReferenciaDemografica] = Demografia,
        [CadastroCitadoPorProcesso.CondicaoDeAtendimento] = Condicao,
        [CadastroCitadoPorProcesso.RecursoDeAtendimento] = Recurso,
        [CadastroCitadoPorProcesso.TipoDeDeficiencia] = Deficiencia,
        [CadastroCitadoPorProcesso.TipoDeBanca] = Banca,
        [CadastroCitadoPorProcesso.CategoriaDeDocumento] = Categoria,
        [CadastroCitadoPorProcesso.TermoDeConsentimento] = Termo,
    };

    internal static IQueryable<Guid> Consultar(UniPlusDbContext contexto, CadastroCitadoPorProcesso cadastro, Guid id) =>
        Consultas.TryGetValue(cadastro, out Func<UniPlusDbContext, Guid, IQueryable<Guid>>? consulta)
            ? consulta(contexto, id)
            : throw new ArgumentOutOfRangeException(nameof(cadastro));

    private static IQueryable<Guid> Oferta(UniPlusDbContext c, Guid id) =>
        c.Set<ConfiguracaoDistribuicaoVagas>().AsNoTracking().Where(v => v.OfertaCursoOrigemId == id).Select(v => v.ProcessoSeletivoId);

    private static IQueryable<Guid> Modalidade(UniPlusDbContext c, Guid id) =>
        from v in c.Set<ConfiguracaoDistribuicaoVagas>().AsNoTracking()
        join m in c.Set<ModalidadeSelecionada>().AsNoTracking() on v.Id equals m.ConfiguracaoDistribuicaoVagasId
        where m.ModalidadeOrigemId == id
        select v.ProcessoSeletivoId;

    private static IQueryable<Guid> Documento(UniPlusDbContext c, Guid id) =>
        c.Set<DocumentoExigido>().AsNoTracking().Where(d => d.TipoDocumentoOrigemId == id).Select(d => d.ProcessoSeletivoId);

    private static IQueryable<Guid> Fase(UniPlusDbContext c, Guid id) =>
        c.Set<FaseCronograma>().AsNoTracking().Where(f => f.TipoFaseOrigemId == id).Select(f => f.ProcessoSeletivoId)
            .Union(c.Set<MotivoDeDecisaoDoProcesso>().AsNoTracking().Where(m => m.Lugar.TipoFaseOrigemId == id).Select(m => m.ProcessoSeletivoId));

    private static IQueryable<Guid> Fada(UniPlusDbContext c, Guid id) =>
        c.Set<ConfiguracaoDoFada>().AsNoTracking().Where(f => f.BaseLegalId == id).Select(f => f.ProcessoSeletivoId);

    private static IQueryable<Guid> Demografia(UniPlusDbContext c, Guid id) =>
        c.Set<ConfiguracaoDistribuicaoVagas>().AsNoTracking().Where(v => v.ReferenciaDemografica != null && v.ReferenciaDemografica.OrigemId == id).Select(v => v.ProcessoSeletivoId);

    private static IQueryable<Guid> Condicao(UniPlusDbContext c, Guid id) =>
        from a in c.Set<AtendimentoEspecializado>().AsNoTracking()
        join item in c.Set<CondicaoOfertada>().AsNoTracking() on a.Id equals item.AtendimentoEspecializadoId
        where item.CondicaoOrigemId == id
        select a.ProcessoSeletivoId;

    private static IQueryable<Guid> Deficiencia(UniPlusDbContext c, Guid id) =>
        from a in c.Set<AtendimentoEspecializado>().AsNoTracking()
        join item in c.Set<DeficienciaAtendida>().AsNoTracking() on a.Id equals item.AtendimentoEspecializadoId
        where item.TipoDeficienciaOrigemId == id
        select a.ProcessoSeletivoId;

    private static IQueryable<Guid> Banca(UniPlusDbContext c, Guid id) =>
        c.Set<BancaRequerida>().AsNoTracking().Where(b => b.Tipo.OrigemId == id).Select(b => EF.Property<Guid>(b, "ProcessoSeletivoId"))
            .Union(c.Set<BancaDaEtapa>().AsNoTracking().Where(b => b.Tipo.OrigemId == id).Select(b => EF.Property<Guid>(b, "ProcessoSeletivoId")));

    private static IQueryable<Guid> Categoria(UniPlusDbContext c, Guid id) =>
        from categoria in c.Set<CategoriaJulgada>().AsNoTracking()
        join banca in c.Set<BancaRequerida>().AsNoTracking() on categoria.BancaRequeridaId equals banca.Id
        where categoria.CategoriaDocumentoOrigemId == id
        select EF.Property<Guid>(banca, "ProcessoSeletivoId");

    private static IQueryable<Guid> Termo(UniPlusDbContext c, Guid id) =>
        c.Set<TermoExigidoFormulario>().AsNoTracking().Where(t => t.TermoId == id).Select(t => t.ProcessoSeletivoId);

    private static IQueryable<Guid> Recurso(UniPlusDbContext c, Guid id) =>
        from a in c.Set<AtendimentoEspecializado>().AsNoTracking()
        join item in c.Set<RecursoOfertado>().AsNoTracking() on a.Id equals item.AtendimentoEspecializadoId
        where item.RecursoOrigemId == id
        select a.ProcessoSeletivoId;

    private static IQueryable<Guid> Unidade(UniPlusDbContext c, Guid id) =>
        c.ProcessosSeletivos.AsNoTracking().Where(p => p.UnidadeAdministradoraOrigemId == id).Select(p => p.Id)
            .Union(c.Set<FaseCronograma>().AsNoTracking().Where(f => f.UnidadeResponsavel != null && f.UnidadeResponsavel.OrigemId == id).Select(f => f.ProcessoSeletivoId));
}
