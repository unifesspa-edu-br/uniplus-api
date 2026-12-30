namespace Unifesspa.UniPlus.Portal.IntegrationTests.Certames;

using Unifesspa.UniPlus.Portal.Application.Certames;
using Unifesspa.UniPlus.Portal.Application.Certames.Origens;

public sealed partial class CertamePublicoEndpointTests
{
    private void ServirResultadosComPapeis(Guid definitivoId, Guid correcaoId)
    {
        ServirCertame();
        CertameDaOrigem certame = ((ConsultaDoCertame.Encontrado)_factory.Contrato.Resposta).Certame;
        _factory.Contrato.Resposta = new ConsultaDoCertame.Encontrado(certame with
        {
            PapeisPorAto = PapeisDosResultados(definitivoId, correcaoId),
            RelacoesPorAto = new Dictionary<Guid, RelacoesDoAto>
            {
                [ResultadoId] = new(new CorrecaoDaOrigem(correcaoId, "Resultado", "1", NaturezaDaCorrecaoDoEvento.Errata), null),
            },
        });
        RegistrarResultados(definitivoId, correcaoId);
    }

    private static Dictionary<Guid, PapelDaPublicacao?> PapeisDosResultados(Guid definitivoId, Guid correcaoId) => new()
    {
        [CriadorId] = null,
        [AvisoId] = null,
        [ResultadoId] = new PapelDaPublicacao("PRELIMINAR", "Preliminar"),
        [definitivoId] = new PapelDaPublicacao("DEFINITIVO", "Definitivo"),
        [correcaoId] = new PapelDaPublicacao("PRELIMINAR", "Preliminar"),
    };

    private void RegistrarResultados(Guid definitivoId, Guid correcaoId)
    {
        _factory.Registro.Resposta = new LeituraDosAtos([AtoCriador(), AtoAviso(),
            new(ResultadoId, "RESULTADO", "Resultado", 2027, "1", new DateOnly(2027, 2, 1), false, null),
            new(definitivoId, "RESULTADO", "Resultado", 2027, "1", new DateOnly(2027, 2, 2), false, null),
            new(correcaoId, "RESULTADO", "Resultado", 2027, "1", new DateOnly(2027, 2, 3), false, null)], null);
    }

}
