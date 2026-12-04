namespace Unifesspa.UniPlus.Autorizacao.Infrastructure.Persistence.Repositories;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.ValueObjects;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>
/// Concessões gravadas de uma pessoa, lidas para a decisão de acesso. O módulo Autorização é o
/// dono das tabelas (ADR-0087), então a leitura mora aqui e o ponto de decisão só consome a porta.
/// </summary>
/// <remarks>
/// Sem cache entre requisições: a revogação vale na requisição seguinte. Dentro da mesma
/// requisição a pessoa é lida uma vez, porque o aprovador de um pedido consulta mais de uma
/// permissão. A permissão que cada concessão dá é calculada a cada requisição, pela regra de <c>ComposicaoEmVigorNoBanco</c>;
/// um cache futuro terá de respeitar a versão da concessão. O perfil desativado continua concedendo as concessões que já existem: desativar
/// só impede concessão nova, e retirar acesso é revogar. O perfil suspenso não concede: as concessões continuam listadas,
/// sem permissão, até a retomada.
/// </remarks>
public sealed class ConcessoesAtivasDoSujeito : IConcessoesAtivasDoSujeito
{
    private readonly UniPlusDbContext _context;
    private readonly TimeProvider _relogio;
    private readonly CatalogoDaAplicacao _catalogo;
    private readonly ICatalogoDePermissoesConsultavel _catalogoDePermissoes;

    private UsuarioRef? _pessoaLida;
    private IReadOnlyList<ConcessaoAtiva>? _concessoesLidas;

    public ConcessoesAtivasDoSujeito(UniPlusDbContext context, TimeProvider relogio, CatalogoDaAplicacao catalogo, ICatalogoDePermissoesConsultavel catalogoDePermissoes)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(relogio);
        ArgumentNullException.ThrowIfNull(catalogo);
        _context = context;
        _relogio = relogio;
        _catalogo = catalogo;
        _catalogoDePermissoes = catalogoDePermissoes ?? throw new ArgumentNullException(nameof(catalogoDePermissoes));
    }

    public async Task<IReadOnlyList<ConcessaoAtiva>> ListarAsync(UsuarioRef pessoa, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pessoa);

        if (_concessoesLidas is not null && pessoa == _pessoaLida)
        {
            return _concessoesLidas;
        }

        List<LinhaDoAcesso> lidas = await LerLinhasAsync(pessoa, cancellationToken).ConfigureAwait(false);
        ConferirOCatalogo(lidas);
        _concessoesLidas = Agrupar(lidas);
        _pessoaLida = pessoa;

        return _concessoesLidas;
    }

    // Uma única instrução SQL: a leitura das concessões, dos códigos que elas dão e do catálogo gravado é consistente sob
    // READ COMMITTED.
    private Task<List<LinhaDoAcesso>> LerLinhasAsync(UsuarioRef pessoa, CancellationToken cancellationToken)
    {
        string emissor = pessoa.Emissor;
        string contaId = pessoa.ContaId;

        IQueryable<Concessao> daPessoa = _context.Concessoes.AsNoTracking()
            .Where(c => c.BeneficiarioEmissor == emissor && c.BeneficiarioContaId == contaId && c.RevogadaEm == null);

        return _context.LinhasDeAcessoComImpressao(daPessoa, _relogio.GetUtcNow()).ToListAsync(cancellationToken);
    }

    // O catálogo gravado que não é o desta instância, ou a falta dele, recusa a decisão: a instância é anterior à implantação
    // que o trocou, e a suspensão que ela não conhece não pode ser contornada.
    private void ConferirOCatalogo(List<LinhaDoAcesso> lidas)
    {
        if (lidas.Exists(l => l.Impressao != _catalogo.Impressao))
        {
            throw new CatalogoDesatualizadoException();
        }
    }

    // A concessão sem permissão continua listada, com a lista vazia; só o código nulo é descartado.
    private List<ConcessaoAtiva> Agrupar(List<LinhaDoAcesso> linhas) =>
    [
        .. linhas.Where(l => l.Linha is not null)
            .GroupBy(l => (l.Linha!.Concessao, l.AceiteValido, l.Governanca))
            .Select(g => ConcessaoAtivaDe(g.Key.Concessao, g.Key.AceiteValido, g.Key.Governanca,
                [.. g.Select(l => l.Linha!.Codigo).OfType<CodigoDePermissao>().Select(static c => c.Valor)])),
    ];

    private ConcessaoAtiva ConcessaoAtivaDe(ConcessaoLida c, bool aceiteValido, bool governanca, IReadOnlyList<string> permissoes) =>
        new(c.Id, c.PerfilId, c.VersaoId, c.PerfilNome.Valor, c.UnidadeId, c.EscopoTipo == TipoDeEscopo.Instituicao, c.ValidaAte, permissoes)
        {
            AguardaAceiteDoTermo = ExigenciaDoTermo.AguardaAceite(aceiteValido, governanca, permissoes, _catalogoDePermissoes),
        };
}
