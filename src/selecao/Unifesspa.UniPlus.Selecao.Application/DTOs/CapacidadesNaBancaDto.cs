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
/// <param name="ResolverConflitoDoInep">Resolver as divergências do retorno do INEP: permissão de resolver conflito e designação à banca.</param>
/// <param name="BancasDeHomologacao">Bancas em que a pessoa pode emitir parecer de homologação.</param>
/// <param name="DecidirHomologacao">Emitir o parecer sobre as inscrições na homologação em alguma banca de homologação.</param>
/// <param name="BancasDeRecurso">Bancas em que a pessoa julga recurso: as que a configuração vigente indica e a que ainda tem recurso pendente, mesmo que a configuração já indique outra.</param>
public sealed record CapacidadesNaBancaDto(
    bool GerarEnvioAoInep,
    bool ImportarRetornoDoInep,
    bool ConsultarRetornoDoInep,
    bool ConsultarEnviosDoInep,
    bool ResolverConflitoDoInep,
    bool DecidirHomologacao,
    IReadOnlyList<BancaDeHomologacaoDto> BancasDeHomologacao,
    IReadOnlyList<BancaDeRecursoDto> BancasDeRecurso);

/// <summary>Uma banca em que a pessoa pode emitir parecer de homologação.</summary>
/// <param name="FaseId">Identificador da fase.</param>
/// <param name="BancaId">Identificador da banca.</param>
/// <param name="Nome">Citação da banca na configuração vigente.</param>
public sealed record BancaDeHomologacaoDto(Guid FaseId, Guid BancaId, string Nome);

/// <summary>Uma banca em que a pessoa julga recurso.</summary>
/// <param name="FaseId">Identificador da fase.</param>
/// <param name="BancaId">Identificador da banca.</param>
/// <param name="Nome">Citação da banca na configuração vigente.</param>
/// <param name="PodePresidir">Se a pessoa conduz o julgamento nessa banca, na presidência ou na vice-presidência.</param>
public sealed record BancaDeRecursoDto(Guid FaseId, Guid BancaId, string Nome, bool PodePresidir);
