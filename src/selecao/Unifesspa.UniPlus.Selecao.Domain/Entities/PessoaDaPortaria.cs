namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Pessoa que consta na portaria. Há uma por portaria e conta: incluir de novo quem foi retirado reabre o mesmo registro, com o termo
/// novo. <see cref="TermoId"/> fica vazio somente em quem vem de designação registrada sem termo.
/// </summary>
public sealed class PessoaDaPortaria : EntityBase
{
    public Guid PortariaId { get; private set; }
    public Guid ProcessoSeletivoId { get; private set; }
    public PessoaDaBanca Pessoa { get; private set; } = null!;
    public Guid? TermoId { get; private set; }

    /// <summary>A análise pela qual a unidade incluiu a pessoa; define a unidade que cuida dela.</summary>
    public Guid AnaliseId { get; private set; }

    public string? IncluidaPorEmissor { get; private set; }
    public string? IncluidaPorContaId { get; private set; }
    public DateTimeOffset IncluidaEm { get; private set; }
    public string? RetiradaPorEmissor { get; private set; }
    public string? RetiradaPorContaId { get; private set; }
    public DateTimeOffset? RetiradaEm { get; private set; }

    public bool Retirada => RetiradaEm is not null;

    private PessoaDaPortaria() { }

    internal static PessoaDaPortaria Criar(Guid portariaId, Guid processoSeletivoId, InclusaoNaPortaria inclusao)
    {
        PessoaDaPortaria pessoa = new() { PortariaId = portariaId, ProcessoSeletivoId = processoSeletivoId };
        pessoa.Incluir(inclusao);
        return pessoa;
    }

    internal void Incluir(InclusaoNaPortaria inclusao)
    {
        Pessoa = inclusao.Pessoa;
        TermoId = inclusao.TermoId;
        AnaliseId = inclusao.AnaliseId;
        IncluidaPorEmissor = inclusao.Autora.Emissor;
        IncluidaPorContaId = inclusao.Autora.ContaId;
        IncluidaEm = inclusao.Instante.ToUniversalTime();
        RetiradaPorEmissor = null;
        RetiradaPorContaId = null;
        RetiradaEm = null;
    }

    internal void Retirar(PessoaDaBanca autora, DateTimeOffset instante)
    {
        RetiradaPorEmissor = autora.Emissor;
        RetiradaPorContaId = autora.ContaId;
        RetiradaEm = instante.ToUniversalTime();
    }

    internal void TrocarTermo(Guid termoId) => TermoId = termoId;

    internal void PassarParaAnalise(Guid analiseId) => AnaliseId = analiseId;
}
