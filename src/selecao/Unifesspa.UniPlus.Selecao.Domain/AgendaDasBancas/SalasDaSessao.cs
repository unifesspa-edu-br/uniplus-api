namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>As duas salas de uma sessão, quem está trabalhando nelas e a revisão que torna antigo o trabalho em curso.</summary>
public sealed class SalasDaSessao
{
    public static readonly TimeSpan DuracaoDaPosse = TimeSpan.FromMinutes(2);

    private SalasDaSessao() { }

    public SalaDaSessao Entrevista { get; private set; } = null!;
    public SalaDaSessao Discussao { get; private set; } = null!;
    public int Revisao { get; private set; }
    public Guid? PosseId { get; private set; }
    public DateTimeOffset? PosseAte { get; private set; }
    public bool Canceladas => Cancelada(Entrevista) || Cancelada(Discussao);
    public bool PodeTentarDeNovo => Entrevista.PodeTentarDeNovo || Discussao.PodeTentarDeNovo;
    public bool PrecisamDePedidoNaInclusao => Canceladas || Entrevista.Situacao == SituacaoDaSala.NaoCriada
        || Discussao.Situacao == SituacaoDaSala.NaoCriada;

    private static bool Cancelada(SalaDaSessao sala) => sala.Situacao is SituacaoDaSala.Cancelada or SituacaoDaSala.PorCancelar;

    public static SalasDaSessao PorCriar(bool temLinkDaEntrevista = false, bool temLinkDaDiscussao = false) => new()
    {
        Entrevista = CriarSala(temLinkDaEntrevista),
        Discussao = CriarSala(temLinkDaDiscussao),
        Revisao = 1,
    };

    private static SalaDaSessao CriarSala(bool temLink)
    {
        SalaDaSessao sala = SalaDaSessao.PorCriar();
        if (temLink) sala.InformarLink();
        return sala;
    }

    public void Reconfigurar()
    {
        Entrevista.Reconfigurar();
        Discussao.Reconfigurar();
        Revisao = checked(Revisao + 1);
    }

    public bool PedirConvites()
    {
        bool entrevista = Entrevista.PedirConvites();
        bool discussao = Discussao.PedirConvites();
        if (!entrevista && !discussao) return false;
        Revisao = checked(Revisao + 1);
        return true;
    }

    public bool TentarDeNovo()
    {
        bool entrevista = Entrevista.TentarDeNovo();
        bool discussao = Discussao.TentarDeNovo();
        if (!entrevista && !discussao) return false;
        Revisao = checked(Revisao + 1);
        return true;
    }

    public void InformarLinks(bool entrevista, bool discussao)
    {
        if (entrevista) Entrevista.InformarLink();
        if (discussao) Discussao.InformarLink();
        if (entrevista || discussao) Revisao = checked(Revisao + 1);
    }

    public void Cancelar()
    {
        Entrevista.Cancelar();
        Discussao.Cancelar();
        Revisao = checked(Revisao + 1);
    }

    public bool TomarPosse(Guid posse, DateTimeOffset agora)
    {
        if (PosseId != posse && PosseAte > agora)
            return false;
        PosseId = posse;
        PosseAte = agora + DuracaoDaPosse;
        return true;
    }

    public bool PosseVale(Guid posse, DateTimeOffset agora) => PosseId == posse && PosseAte > agora;

    public void LiberarPosse(Guid posse)
    {
        if (PosseId != posse) return;
        PosseId = null;
        PosseAte = null;
    }

    public override string ToString() => nameof(SalasDaSessao);
}
