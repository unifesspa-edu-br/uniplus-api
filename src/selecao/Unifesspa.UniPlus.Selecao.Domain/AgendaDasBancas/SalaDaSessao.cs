namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

/// <summary>Guarda o progresso de uma sala. Respostas fora da etapa esperada são ignoradas e retornam falso.</summary>
public sealed class SalaDaSessao
{
    private static readonly TimeSpan[] Intervalos =
    [TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)];

    private SalaDaSessao() { }

    public SituacaoDaSala Situacao { get; private set; }
    public SituacaoDosConvites Convites { get; private set; } = SituacaoDosConvites.PorEnviar;
    public string? EventoId { get; private set; }
    public string? SalaId { get; private set; }
    public bool RestricaoConfirmada { get; private set; }
    public bool GravacaoConfirmada { get; private set; }
    public int Tentativas { get; private set; }
    public DateTimeOffset? ProximaTentativaEm { get; private set; }
    public bool TemEventoALimpar => Situacao == SituacaoDaSala.LinkInformado && EventoId is not null;
    public bool TemTrabalhoPendente => AceitaFalha();
    public bool PodeTentarDeNovo => Situacao == SituacaoDaSala.NaoCriada ||
        (Situacao == SituacaoDaSala.Pronta && Convites is SituacaoDosConvites.NaoEnviados or SituacaoDosConvites.EnviadosSemTodaABanca);

    public bool TentarDeNovo() => PodeTentarDeNovo && (Situacao == SituacaoDaSala.NaoCriada ? Reconfigurar() : PedirConvites());

    public static SalaDaSessao PorCriar() => new() { Situacao = SituacaoDaSala.PorCriar };

    public bool ReservarEvento(string eventoId)
    {
        if (Situacao != SituacaoDaSala.PorCriar)
            return false;
        EventoId ??= eventoId;
        return true;
    }

    public bool EventoCriado()
    {
        if (Situacao != SituacaoDaSala.PorCriar || EventoId is null)
            return false;
        Situacao = SituacaoDaSala.AguardandoConferencia;
        return true;
    }

    public bool ConferenciaDisponivel(string salaId)
    {
        if (Situacao != SituacaoDaSala.AguardandoConferencia)
            return false;
        SalaId = salaId;
        Situacao = SituacaoDaSala.Configurando;
        return true;
    }

    public bool RegistrarConfiguracao(bool restrita, bool gravacaoConfere)
    {
        if (Situacao != SituacaoDaSala.Configurando)
            return false;
        RestricaoConfirmada = restrita;
        GravacaoConfirmada = gravacaoConfere;
        if (RestricaoConfirmada && GravacaoConfirmada)
        {
            Situacao = SituacaoDaSala.Pronta;
            ZerarTentativas();
        }
        return true;
    }

    /// <summary>Solicita o envio dos convites da sala.</summary>
    public bool PedirConvites()
    {
        if (Situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada or SituacaoDaSala.LinkInformado)
            return false;
        Convites = SituacaoDosConvites.PorEnviar;
        if (Situacao == SituacaoDaSala.Pronta) ZerarTentativas();
        return true;
    }

    /// <summary>Registra o resultado do envio dos convites.</summary>
    public bool RegistrarConvites(bool faltaEmailNaBanca)
    {
        if (!ConvitesPendentes()) return false;
        Convites = faltaEmailNaBanca ? SituacaoDosConvites.EnviadosSemTodaABanca : SituacaoDosConvites.Enviados;
        ZerarTentativas();
        return true;
    }

    public bool FalhaTemporaria(DateTimeOffset agora)
    {
        if (!AceitaFalha())
            return false;
        Tentativas = checked(Tentativas + 1);
        if (Tentativas > Intervalos.Length && !DeveContinuarTentando())
        {
            EncerrarTentativas();
            return true;
        }
        ProximaTentativaEm = agora + Intervalos[Math.Min(Tentativas - 1, Intervalos.Length - 1)];
        return true;
    }

    public bool FalhaDefinitiva(DateTimeOffset agora)
    {
        if (!AceitaFalha())
            return false;
        if (Situacao is not (SituacaoDaSala.PorCancelar or SituacaoDaSala.LinkInformado))
        {
            EncerrarTentativas();
        }
        else
            ProximaTentativaEm = agora + Intervalos[^1];
        return true;
    }

    public bool Reconfigurar()
    {
        if (!AceitaReconfiguracao())
            return false;
        if (Situacao == SituacaoDaSala.Cancelada) EventoId = null;
        if (Situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada) ApagarProgresso();
        Situacao = Situacao is SituacaoDaSala.Pronta or SituacaoDaSala.Configurando || SalaId is not null
            ? SituacaoDaSala.Configurando : SituacaoDaSala.PorCriar;
        GravacaoConfirmada = false;
        Convites = SituacaoDosConvites.PorEnviar;
        ZerarTentativas();
        return true;
    }

    public bool EventoAusente()
    {
        if (Situacao != SituacaoDaSala.AguardandoConferencia && Situacao != SituacaoDaSala.Configurando
            && (Situacao != SituacaoDaSala.PorCriar || EventoId is null))
            return false;
        EventoId = null;
        ApagarProgresso();
        Situacao = SituacaoDaSala.PorCriar;
        Convites = SituacaoDosConvites.PorEnviar;
        return true;
    }

    public bool Cancelar()
    {
        if (Situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada or SituacaoDaSala.LinkInformado)
            return false;
        Situacao = EventoId is null ? SituacaoDaSala.Cancelada : SituacaoDaSala.PorCancelar;
        ZerarTentativas();
        return true;
    }

    public bool CancelamentoConfirmado()
    {
        if (Situacao == SituacaoDaSala.LinkInformado && EventoId is not null)
        {
            EventoId = null;
            SalaId = null;
            ZerarTentativas();
            return true;
        }
        if (Situacao != SituacaoDaSala.PorCancelar)
            return false;
        Situacao = SituacaoDaSala.Cancelada;
        ProximaTentativaEm = null;
        return true;
    }

    public void InformarLink()
    {
        Situacao = SituacaoDaSala.LinkInformado;
        ZerarTentativas();
    }

    public bool AceitaLinkInformado(bool integracaoLigada) =>
        !integracaoLigada || Situacao is SituacaoDaSala.NaoCriada or SituacaoDaSala.LinkInformado;

    public override string ToString() => $"{nameof(SalaDaSessao)}: {Situacao}";

    private bool AceitaFalha() => Situacao is SituacaoDaSala.PorCriar or SituacaoDaSala.AguardandoConferencia
        or SituacaoDaSala.Configurando or SituacaoDaSala.PorCancelar || TemEventoALimpar || ConvitesPendentes();

    private bool ConvitesPendentes() => Situacao == SituacaoDaSala.Pronta && Convites == SituacaoDosConvites.PorEnviar;

    private bool DeveContinuarTentando() => Situacao is SituacaoDaSala.PorCancelar or SituacaoDaSala.LinkInformado || ConvitesPendentes();

    private void EncerrarTentativas()
    {
        if (ConvitesPendentes()) Convites = SituacaoDosConvites.NaoEnviados;
        else Situacao = SituacaoDaSala.NaoCriada;
        ProximaTentativaEm = null;
    }

    private bool AceitaReconfiguracao() => Situacao is SituacaoDaSala.Pronta or SituacaoDaSala.Configurando
        or SituacaoDaSala.NaoCriada or SituacaoDaSala.PorCancelar or SituacaoDaSala.Cancelada;

    private void ZerarTentativas()
    {
        Tentativas = 0;
        ProximaTentativaEm = null;
    }

    private void ApagarProgresso()
    {
        SalaId = null;
        RestricaoConfirmada = false;
        GravacaoConfirmada = false;
    }
}
