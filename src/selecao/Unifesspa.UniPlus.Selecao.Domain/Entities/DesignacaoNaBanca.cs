namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Linq.Expressions;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DesignacaoNaBanca : EntityBase
{
    private static readonly Func<DesignacaoNaBanca, bool> AvaliarEmMontagem = EmMontagem.Compile();

    public Guid BancaId { get; private set; }
    public Guid? PortariaId { get; private set; }
    public PessoaDaBanca Pessoa { get; private set; } = null!;
    public TitularidadeNaBanca Titularidade { get; private set; }
    public FuncaoNaBanca FuncaoNaBanca { get; private set; }
    public DateTimeOffset VigenteDe { get; private set; }
    public DateTimeOffset? VigenteAte { get; private set; }
    public DateTimeOffset? DesignadaEm { get; private set; }
    public string? DesignadaPorEmissor { get; private set; }
    public string? DesignadaPorContaId { get; private set; }
    public Guid? VersaoConfiguracaoId { get; private set; }
    public DateTimeOffset? RevogadaEm { get; private set; }
    public string? RevogadaPorEmissor { get; private set; }
    public string? RevogadaPorContaId { get; private set; }

    private DesignacaoNaBanca() { }

    public static DesignacaoNaBanca Criar(Guid bancaId, PessoaDaBanca pessoa, TitularidadeNaBanca titularidade,
        FuncaoNaBanca funcaoNaBanca, DateTimeOffset vigenteDe, DateTimeOffset? vigenteAte = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(pessoa);
        ValidarFuncao(funcaoNaBanca, titularidade, nameof(funcaoNaBanca));
        ValidarVigencia(JanelaDeTempo.EmUtc(vigenteDe)!.Value, JanelaDeTempo.EmUtc(vigenteAte));
        return new DesignacaoNaBanca
        {
            BancaId = bancaId,
            Pessoa = pessoa,
            Titularidade = titularidade,
            FuncaoNaBanca = funcaoNaBanca,
            VigenteDe = JanelaDeTempo.EmUtc(vigenteDe)!.Value,
            VigenteAte = JanelaDeTempo.EmUtc(vigenteAte)
        };
    }

    /// <summary>Liga a linha em montagem à portaria de que a pessoa foi escolhida.</summary>
    public void EscolhidaNaPortaria(Guid portariaId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(portariaId, Guid.Empty);
        if (FoiDesignada)
        {
            throw new InvalidOperationException("A designação já foi registrada.");
        }

        PortariaId = portariaId;
    }

    public void Designar(Guid portariaId, Guid versaoConfiguracaoId, PessoaDaBanca autora, DateTimeOffset instanteDoAto)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(portariaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(autora);
        if (FoiDesignada) { throw new InvalidOperationException("A designação já foi registrada."); }
        PortariaId = portariaId;
        VersaoConfiguracaoId = versaoConfiguracaoId;
        DesignadaPorEmissor = autora.Emissor;
        DesignadaPorContaId = autora.ContaId;
        DesignadaEm = JanelaDeTempo.EmUtc(instanteDoAto);
    }

    public Result Revogar(PessoaDaBanca autora, DateTimeOffset instanteDaOperacao)
    {
        ArgumentNullException.ThrowIfNull(autora);
        if (!FoiDesignada) { return Result.Failure(ComposicaoDaBancaErrors.DesignacaoEmMontagem(Id)); }
        if (Estado == EstadoDaDesignacaoNaBanca.Revogada) { return Result.Failure(ComposicaoDaBancaErrors.DesignacaoJaRevogada(Id)); }
        instanteDaOperacao = JanelaDeTempo.EmUtc(instanteDaOperacao)!.Value;
        if (instanteDaOperacao < DesignadaEm) { throw new InvalidOperationException("O instante é anterior à designação."); }

        RevogadaEm = instanteDaOperacao;
        RevogadaPorEmissor = autora.Emissor;
        RevogadaPorContaId = autora.ContaId;
        return Result.Success();
    }

    public void AlterarFuncao(FuncaoNaBanca nova)
    {
        if (FoiDesignada) { throw new InvalidOperationException("A designação já foi registrada."); }
        ValidarFuncao(nova, Titularidade, nameof(nova));
        FuncaoNaBanca = nova;
    }

    public static Expression<Func<DesignacaoNaBanca, bool>> EmMontagem =>
        designacao => designacao.DesignadaEm == null && designacao.RevogadaEm == null;

    public EstadoDaDesignacaoNaBanca Estado => RevogadaEm is not null ? EstadoDaDesignacaoNaBanca.Revogada :
        AvaliarEmMontagem(this) ? EstadoDaDesignacaoNaBanca.EmMontagem : EstadoDaDesignacaoNaBanca.Designada;

    public bool FoiDesignada => Estado != EstadoDaDesignacaoNaBanca.EmMontagem;

    public static Expression<Func<DesignacaoNaBanca, bool>> VigenteNoInstante(DateTimeOffset instante) =>
        designacao => designacao.DesignadaEm != null && designacao.DesignadaEm <= instante &&
            (designacao.RevogadaEm == null || instante < designacao.RevogadaEm) &&
            designacao.VigenteDe <= instante && (designacao.VigenteAte == null || instante < designacao.VigenteAte);

    public static Expression<Func<DesignacaoNaBanca, bool>> RegistradaVigenteOuFutura(DateTimeOffset instante) =>
        designacao => designacao.DesignadaEm != null && designacao.DesignadaEm <= instante &&
            (designacao.RevogadaEm == null || instante < designacao.RevogadaEm) &&
            (designacao.VigenteAte == null || instante < designacao.VigenteAte);

    public bool CompoeAComposicaoEm(DateTimeOffset instante) =>
        !FoiDesignada || (Estado == EstadoDaDesignacaoNaBanca.Designada && (VigenteAte is null || instante < VigenteAte));

    public bool VigenteEm(DateTimeOffset instante) => VigenteNoInstante(instante).Compile(preferInterpretation: true)(this);

    /// <summary>Se o período da designação alcança o instante, registrada ou ainda em montagem.</summary>
    public bool NoPeriodoEm(DateTimeOffset instante) => VigenteDe <= instante && (VigenteAte is null || instante < VigenteAte);

    private static void ValidarFuncao(FuncaoNaBanca funcao, TitularidadeNaBanca titularidade, string parametro)
    {
        if (!FuncaoCompativel(titularidade, funcao))
        {
            throw new ArgumentException("A função da banca exige titularidade válida.", parametro);
        }
    }

    internal static bool FuncaoCompativel(TitularidadeNaBanca titularidade, FuncaoNaBanca funcao) =>
        Enum.IsDefined(titularidade) && Enum.IsDefined(funcao) &&
        (funcao == Enums.FuncaoNaBanca.Integrante || titularidade == TitularidadeNaBanca.Titular);

    internal static bool VigenciaValida(DateTimeOffset inicio, DateTimeOffset? fim) =>
        fim is null || JanelaDeTempo.EmUtc(fim) > JanelaDeTempo.EmUtc(inicio);

    private static void ValidarVigencia(DateTimeOffset inicio, DateTimeOffset? fim)
    {
        if (!VigenciaValida(inicio, fim)) { throw new ArgumentException("O fim da vigência deve ser posterior ao início.", nameof(fim)); }
    }
}
