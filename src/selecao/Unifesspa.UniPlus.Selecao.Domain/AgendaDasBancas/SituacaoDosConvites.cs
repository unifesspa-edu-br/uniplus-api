namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Situação dos convites para uma sala da sessão.</summary>
public enum SituacaoDosConvites
{
    [CodigoDeContrato("POR_ENVIAR", "Convites por enviar")]
    PorEnviar = 1,
    [CodigoDeContrato("ENVIADOS", "Convites enviados")]
    Enviados = 2,
    [CodigoDeContrato("ENVIADOS_SEM_TODA_A_BANCA", "Convites enviados; falta o e-mail institucional de integrante da banca")]
    EnviadosSemTodaABanca = 3,
    [CodigoDeContrato("NAO_ENVIADOS", "Convites não enviados")]
    NaoEnviados = 4,
}
