namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>
/// O que a pessoa pode fazer, pelas bancas do processo, nos atos que dependem de designação: cada campo é verdadeiro quando
/// existe ao menos uma banca do processo em que ela tem a concessão na unidade da fase, a designação e a função que o ato pede
/// e o termo de confidencialidade em dia. Não afirma que a edição, a inscrição ou a ocorrência de um ato específico o admitem.
/// </summary>
/// <param name="GerarEnvioAoInep">Gerar e baixar o arquivo de envio ao INEP: presidência da banca em exercício.</param>
/// <param name="ImportarRetornoDoInep">Importar o arquivo de retorno do INEP: presidência da banca em exercício.</param>
/// <param name="ConsultarRetornoDoInep">Consultar os lotes importados do retorno do INEP: designação à banca.</param>
/// <param name="ConsultarEnviosDoInep">Consultar os envios ao INEP já gerados: designação à banca.</param>
/// <param name="DecidirHomologacao">Decidir a homologação das inscrições: ainda sem ato que a conceda, vem sempre falso.</param>
public sealed record CapacidadesNaBancaDto(
    bool GerarEnvioAoInep,
    bool ImportarRetornoDoInep,
    bool ConsultarRetornoDoInep,
    bool ConsultarEnviosDoInep,
    bool DecidirHomologacao);
