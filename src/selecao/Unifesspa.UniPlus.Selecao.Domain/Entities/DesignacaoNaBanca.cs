namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Linq.Expressions;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class DesignacaoNaBanca : EntityBase
{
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
        ValidarVigencia(vigenteDe, vigenteAte);
        return new DesignacaoNaBanca
        {
            BancaId = bancaId,
            Pessoa = pessoa,
            Titularidade = titularidade,
            FuncaoNaBanca = funcaoNaBanca,
            VigenteDe = vigenteDe,
            VigenteAte = vigenteAte
        };
    }

    public void Designar(Guid portariaId, Guid versaoConfiguracaoId, PessoaDaBanca autora, DateTimeOffset instanteDoAto)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(portariaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(versaoConfiguracaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(autora);
        if (DesignadaEm is not null) { throw new InvalidOperationException("A designação já foi registrada."); }
        PortariaId = portariaId;
        VersaoConfiguracaoId = versaoConfiguracaoId;
        DesignadaPorEmissor = autora.Emissor;
        DesignadaPorContaId = autora.ContaId;
        DesignadaEm = instanteDoAto;
    }

    public Result Revogar(PessoaDaBanca autora, DateTimeOffset instanteDaOperacao)
    {
        ArgumentNullException.ThrowIfNull(autora);
        if (DesignadaEm is null) { return Result.Failure(ComposicaoDaBancaErrors.DesignacaoEmMontagem(Id)); }
        if (RevogadaEm is not null) { return Result.Failure(ComposicaoDaBancaErrors.DesignacaoJaRevogada(Id)); }
        if (instanteDaOperacao < DesignadaEm) { throw new InvalidOperationException("O instante é anterior à designação."); }

        RevogadaEm = instanteDaOperacao;
        RevogadaPorEmissor = autora.Emissor;
        RevogadaPorContaId = autora.ContaId;
        return Result.Success();
    }

    public void AlterarFuncao(FuncaoNaBanca nova)
    {
        if (DesignadaEm is not null) { throw new InvalidOperationException("A designação já foi registrada."); }
        ValidarFuncao(nova, Titularidade, nameof(nova));
        FuncaoNaBanca = nova;
    }

    public static Expression<Func<DesignacaoNaBanca, bool>> VigenteNoInstante(DateTimeOffset instante) =>
        designacao => designacao.DesignadaEm != null && designacao.DesignadaEm <= instante &&
            (designacao.RevogadaEm == null || instante < designacao.RevogadaEm) &&
            designacao.VigenteDe <= instante && (designacao.VigenteAte == null || instante < designacao.VigenteAte);

    public bool VigenteEm(DateTimeOffset instante) => VigenteNoInstante(instante).Compile()(this);

    private static void ValidarFuncao(FuncaoNaBanca funcao, TitularidadeNaBanca titularidade, string parametro)
    {
        if (!Enum.IsDefined(titularidade) || !Enum.IsDefined(funcao) ||
            (funcao != Enums.FuncaoNaBanca.Integrante && titularidade != TitularidadeNaBanca.Titular))
        {
            throw new ArgumentException("A função da banca exige titularidade válida.", parametro);
        }
    }

    private static void ValidarVigencia(DateTimeOffset inicio, DateTimeOffset? fim)
    {
        if (fim <= inicio) { throw new ArgumentException("O fim da vigência deve ser posterior ao início.", nameof(fim)); }
    }
}
