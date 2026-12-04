namespace Unifesspa.UniPlus.Autorizacao.Application.DTOs;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

public enum TipoDeTermoPendente
{
    [CodigoDeContrato("TERMO_DE_CONFIDENCIALIDADE", "Termo de Confidencialidade e Responsabilidade")]
    TermoDeConfidencialidade = 1,
}
