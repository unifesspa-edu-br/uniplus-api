namespace Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Queries.DadosCandidato;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Implementação de <see cref="IDadoCandidatoReader"/> (ADR-0056, ADR-0111) e de
/// <see cref="IDadoCandidatoDoCatalogoReader"/>: leitura direta do catálogo <c>dados_do_candidato</c>
/// (<c>AsNoTracking</c>), a mesma para as duas portas. Sem cache — o catálogo é de baixo volume, e o
/// congelamento por valor no consumidor (ADR-0061) dispensa releitura quente
/// (mesmo padrão do <c>TipoDocumentoReader</c>).
/// </summary>
internal sealed class DadoCandidatoReader : IDadoCandidatoReader, IDadoCandidatoDoCatalogoReader
{
    private readonly UniPlusDbContext _dbContext;

    public DadoCandidatoReader(UniPlusDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<DadoCandidatoView>> ListarAsync(
        CancellationToken cancellationToken = default) =>
        ParaViews(await LerTodosAsync(cancellationToken).ConfigureAwait(false));

    async Task<IReadOnlyList<DadoDoCatalogoDto>> IDadoCandidatoDoCatalogoReader.ListarAsync(
        CancellationToken cancellationToken) =>
        ParaDadosDoCatalogo(await LerTodosAsync(cancellationToken).ConfigureAwait(false));

    public async Task<DadoCandidatoView?> ObterPorCodigoAsync(
        string codigo,
        CancellationToken cancellationToken = default)
    {
        DadosLidos? lidos = await LerPorCodigoAsync(codigo, cancellationToken).ConfigureAwait(false);
        return lidos is null ? null : ParaViews(lidos).Single();
    }

    async Task<DadoDoCatalogoDto?> IDadoCandidatoDoCatalogoReader.ObterPorCodigoAsync(
        string codigo,
        CancellationToken cancellationToken)
    {
        DadosLidos? lidos = await LerPorCodigoAsync(codigo, cancellationToken).ConfigureAwait(false);
        return lidos is null ? null : ParaDadosDoCatalogo(lidos).Single();
    }

    public async Task<IReadOnlyDictionary<string, QuantidadeDeValores>> ListarQuantidadesPorCodigoAsync(
        IReadOnlyCollection<string> codigos,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(codigos);
        return await _dbContext.DadosCandidato
            .AsNoTracking()
            .Where(f => codigos.Contains(f.Codigo))
            .Select(static f => new { f.Codigo, f.Cardinalidade })
            .ToDictionaryAsync(static f => f.Codigo, static f => f.Cardinalidade, StringComparer.Ordinal, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<string, IReadOnlyList<RegraDerivacao>>> ListarRegrasPadraoAsync(
        CancellationToken cancellationToken = default)
    {
        List<DadoCandidato> dados = await _dbContext.DadosCandidato
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return dados
            .Where(static f => f.RegrasPadrao.Count > 0 && VinculoDeDado.Usa(f.Binding, MecanismoDoVinculo.RegraDeDerivacao))
            .ToDictionary(static f => f.Codigo, static f => f.RegrasPadrao, StringComparer.Ordinal);
    }

    private async Task<DadosLidos> LerTodosAsync(CancellationToken cancellationToken)
    {
        List<DadoCandidato> dados = await _dbContext.DadosCandidato
            .AsNoTracking()
            .Include(f => f.ValoresDominioDeclarados)
            .OrderBy(f => f.Codigo)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, DadoCandidato> porCodigo = dados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);
        return new(dados, porCodigo, await TiposDeficienciaSeAlgumUsaAsync(dados, cancellationToken).ConfigureAwait(false));
    }

    private async Task<DadosLidos?> LerPorCodigoAsync(string codigo, CancellationToken cancellationToken)
    {
        if (await DadoComValoresAsync(codigo, cancellationToken).ConfigureAwait(false) is not { } dado)
        {
            return null;
        }

        // O agregado expõe os valores do dado de membro, que vem junto.
        Dictionary<string, DadoCandidato> porCodigo = new(StringComparer.Ordinal) { [dado.Codigo] = dado };
        if (dado.DadoDeMembroAgregado is { } membro
            && await DadoComValoresAsync(membro, cancellationToken).ConfigureAwait(false) is { } doMembro)
        {
            porCodigo[doMembro.Codigo] = doMembro;
        }

        return new([dado], porCodigo, await TiposDeficienciaSeAlgumUsaAsync([dado], cancellationToken).ConfigureAwait(false));
    }

    private Task<DadoCandidato?> DadoComValoresAsync(string codigo, CancellationToken cancellationToken) =>
        _dbContext.DadosCandidato
            .AsNoTracking()
            .Include(f => f.ValoresDominioDeclarados)
            .FirstOrDefaultAsync(f => f.Codigo == codigo, cancellationToken);

    private static List<DadoCandidatoView> ParaViews(DadosLidos lidos) =>
        [.. lidos.Dados.Select(f => ParaView(f, lidos))];

    private static List<DadoDoCatalogoDto> ParaDadosDoCatalogo(DadosLidos lidos) =>
        [.. lidos.Dados.Select(f => new DadoDoCatalogoDto(ParaView(f, lidos), OperadoresAdmitidosDoDado.De(f)))];

    /// <summary>
    /// Os valores do dado de fonte <see cref="FonteValoresDado.TiposDeDeficiencia"/>: os tipos do cadastro,
    /// pelo código, com o nome como rótulo, em ordem de código. O tipo removido entra inativo, como o
    /// valor desativado de um dado de valores próprios, para que a condição que já o cita continue
    /// resolvendo; o código recriado vale pelo tipo vivo. <see langword="null"/> quando nenhum dado
    /// lido usa a fonte, ou quando o cadastro está vazio.
    /// </summary>
    private async Task<IReadOnlyList<DadoValorDominioViewItem>?> TiposDeficienciaSeAlgumUsaAsync(
        IEnumerable<DadoCandidato> dados, CancellationToken cancellationToken)
    {
        if (!dados.Any(static f => f.FonteValores == FonteValoresDado.TiposDeDeficiencia))
        {
            return null;
        }

        DadoValorDominioViewItem[] tipos = ComoValoresDoDado(await LerCadastroDeTiposAsync(cancellationToken).ConfigureAwait(false));
        return tipos.Length == 0 ? null : tipos;
    }

    private Task<List<TipoDoCadastro>> LerCadastroDeTiposAsync(CancellationToken cancellationToken) =>
        _dbContext.TiposDeficiencia
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Select(static t => new TipoDoCadastro(t.Codigo, t.Nome, t.IsDeleted, t.DeletedAt))
            .ToListAsync(cancellationToken);

    private static DadoValorDominioViewItem[] ComoValoresDoDado(IEnumerable<TipoDoCadastro> cadastro) =>
        [.. cadastro
            .GroupBy(static t => t.Codigo.Valor, StringComparer.Ordinal)
            .Select(static g => g.FirstOrDefault(static t => !t.Removido) ?? g.MaxBy(static t => t.RemovidoEm)!)
            .OrderBy(static t => t.Codigo.Valor, StringComparer.Ordinal)
            .Select(static (t, ordem) => new DadoValorDominioViewItem(t.Codigo.Valor, t.Nome, ordem, Ativo: !t.Removido))];

    private static DadoCandidatoView ParaView(DadoCandidato f, DadosLidos lidos)
    {
        IReadOnlyList<DadoValorDominioViewItem>? valores = ValoresDoDado(f, lidos);
        return new(
            f.Id, f.Codigo, f.Nome, f.Descricao,
            CodigoComRotulo<TipoDoDado>.De(f.Dominio), CodigoComRotulo<OrigemDado>.De(f.Origem), CodigoComRotulo<QuantidadeDeValores>.De(f.Cardinalidade),
            valores?.Select(static v => v.Codigo).ToList(),
            f.PontoResolucao, f.Binding, valores, f.FonteValores is { } fonte ? CodigoComRotulo<FonteValoresDado>.De(fonte) : null,
            f.Ativo, CodigoComRotulo<ClassificacaoDeProtecao>.De(f.ClassificacaoProtecao), CodigoComRotulo<HipoteseLegalTratamento>.De(f.HipoteseLegal), f.FinalidadeTratamento,
            f.Aprovacao.EstaAprovada, f.Formato is { } formato ? CodigoComRotulo<FormatoTexto>.De(formato) : null,
            CodigoComRotulo<EscopoDado>.De(f.Escopo), f.ComponenteExibicao is { } componente ? CodigoComRotulo<ComponenteDeExibicao>.De(componente) : null)
        { Dependencias = [.. lidos.Calculados.Buscar(f.Codigo)?.Dependencias ?? []] };
    }

    private static IReadOnlyList<DadoValorDominioViewItem>? ValoresDoDado(DadoCandidato f, DadosLidos lidos) =>
        f.FonteValores == FonteValoresDado.TiposDeDeficiencia
            ? lidos.TiposDeficiencia
            : ParaValoresDominioDeclarados(VocabularioDoCatalogo.ValoresDe(f, lidos.PorCodigo));

    private static IReadOnlyList<DadoValorDominioViewItem>? ParaValoresDominioDeclarados(
        IReadOnlyCollection<DadoValorDominio> valores) =>
        valores.Count == 0
            ? null
            : [.. valores
                .OrderBy(v => v.Ordem)
                .ThenBy(v => v.Codigo, StringComparer.Ordinal)
                .Select(v => new DadoValorDominioViewItem(v.Codigo, v.Descricao, v.Ordem, v.Ativo, v.Orientacao))];

    private sealed record DadosLidos(
        IReadOnlyList<DadoCandidato> Dados,
        IReadOnlyDictionary<string, DadoCandidato> PorCodigo,
        IReadOnlyList<DadoValorDominioViewItem>? TiposDeficiencia)
    {
        public DadosCalculadosDoCatalogo Calculados { get; } = DadosCalculadosDoCatalogo.De(Dados);
    }

    private sealed record TipoDoCadastro(CodigoTipoDeficiencia Codigo, string Nome, bool Removido, DateTimeOffset? RemovidoEm);
}
