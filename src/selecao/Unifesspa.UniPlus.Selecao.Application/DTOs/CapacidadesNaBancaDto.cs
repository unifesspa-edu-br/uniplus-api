namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O que a pessoa pode fazer, pelas bancas do processo, nos atos que dependem de designação: cada campo é verdadeiro quando
/// existe ao menos uma banca do processo em que ela tem a concessão na unidade da fase, a designação e a função que o ato pede
/// e o termo de confidencialidade em dia. Não afirma que a edição, a inscrição ou a ocorrência de um ato específico o admitem:
/// a capacidade só diz que a pessoa pode atuar na banca, não que já há cálculo da classificação sobre o qual emitir parecer.
/// </summary>
/// <param name="GerarEnvioAoInep">Gerar e baixar o arquivo de envio ao INEP: presidência da banca em exercício.</param>
/// <param name="ImportarRetornoDoInep">Importar o arquivo de retorno do INEP: presidência da banca em exercício.</param>
/// <param name="ConsultarRetornoDoInep">Consultar os lotes importados do retorno do INEP: designação à banca.</param>
/// <param name="ConsultarEnviosDoInep">Consultar os envios ao INEP já gerados: designação à banca.</param>
/// <param name="ResolverConflitoDoInep">Resolver as divergências do retorno do INEP: permissão de resolver conflito e designação à banca.</param>
/// <param name="DecidirHomologacao">Emitir o parecer sobre as inscrições na homologação em alguma banca de homologação.</param>
/// <param name="BancasDeHomologacao">Bancas em que a pessoa pode emitir parecer de homologação.</param>
/// <param name="BancasDeAvaliacao">Bancas em que a pessoa pode ver os cadastros a avaliar; vazia quando não há nenhuma.</param>
/// <param name="EmitirParecerDaClassificacao">Emitir o parecer sobre a classificação em alguma banca que a avalia.</param>
/// <param name="BancasDaClassificacao">Bancas em que a pessoa pode emitir parecer sobre a classificação.</param>
/// <param name="BancasDeRecurso">Bancas em que a pessoa julga recurso: as que a configuração vigente indica e a que ainda tem recurso pendente, mesmo que a configuração já indique outra.</param>
public sealed record CapacidadesNaBancaDto(
    bool GerarEnvioAoInep,
    bool ImportarRetornoDoInep,
    bool ConsultarRetornoDoInep,
    bool ConsultarEnviosDoInep,
    bool ResolverConflitoDoInep,
    bool DecidirHomologacao,
    IReadOnlyList<BancaParaEmitirParecerDto> BancasDeHomologacao,
    IReadOnlyList<BancaDeAvaliacaoDto> BancasDeAvaliacao,
    bool EmitirParecerDaClassificacao,
    IReadOnlyList<BancaParaEmitirParecerDto> BancasDaClassificacao,
    IReadOnlyList<BancaDeRecursoDto> BancasDeRecurso)
{
    /// <summary>
    /// Bancas de etapa que marcam sessões com as pessoas convocadas e em cuja agenda a pessoa tem alguma permissão, na ordem das fases. A banca
    /// em que ela não tem nenhuma não aparece. Quem só agenda pela unidade, sem estar designado à banca nem indicar a banca das
    /// pessoas convocadas, não a vê aqui nem abre a agenda dela.
    /// </summary>
    public required IReadOnlyList<BancaComSessoesDto> BancasComSessoes { get; init; }
}

/// <summary>Uma banca em cuja agenda a pessoa tem alguma permissão.</summary>
/// <param name="FaseId">Identificador da fase.</param>
/// <param name="EtapaId">Identificador da etapa.</param>
/// <param name="BancaId">Identificador da banca.</param>
/// <param name="Nome">Citação da banca na configuração vigente.</param>
/// <param name="PodeAgendar">
/// Se a pessoa pode marcar e alterar as sessões: por conduzir a banca, ou por agendar pela unidade estando também designada a ela ou indicando a
/// banca das pessoas convocadas; falso na banca encerrada.
/// </param>
/// <param name="PodeAbrirLinks">Se a pessoa pode abrir os links das salas, por estar designada à banca.</param>
/// <param name="Encerrada">Se a unidade encerrou a banca, que não aceita mais marcação, alteração nem inclusão de pessoa.</param>
public sealed record BancaComSessoesDto(Guid FaseId, Guid EtapaId, Guid BancaId, string Nome, bool PodeAgendar, bool PodeAbrirLinks, bool Encerrada);

/// <summary>Uma banca em que a pessoa pode emitir parecer.</summary>
/// <param name="FaseId">Identificador da fase.</param>
/// <param name="BancaId">Identificador da banca.</param>
/// <param name="Nome">O nome que a unidade deu à banca ou, sem ele, a citação dela na configuração vigente.</param>
public sealed record BancaParaEmitirParecerDto(Guid FaseId, Guid BancaId, string Nome);

/// <summary>Uma banca de etapa em que a pessoa pode ver os cadastros a avaliar.</summary>
/// <param name="FaseId">Identificador da fase.</param>
/// <param name="EtapaId">Identificador da etapa.</param>
/// <param name="BancaId">Identificador da banca.</param>
/// <param name="Nome">O nome que a unidade deu à banca ou, sem ele, a citação dela na configuração vigente.</param>
/// <param name="PodeConduzir">Se a pessoa conduz o trabalho da banca: abre qualquer cadastro dela e os atribui.</param>
/// <param name="Papel">Código do que a banca faz no processo, na configuração vigente.</param>
/// <param name="ModoDeDeliberacao">Código de como a banca delibera, na configuração vigente.</param>
public sealed record BancaDeAvaliacaoDto(
    Guid FaseId,
    Guid EtapaId,
    Guid BancaId,
    string Nome,
    bool PodeConduzir,
    [property: AceitaCodigosDe<PapelDaBanca>] string Papel,
    [property: AceitaCodigosDe<ModoDeDeliberacao>] string ModoDeDeliberacao);

/// <summary>Uma banca em que a pessoa julga recurso.</summary>
/// <param name="FaseId">Identificador da fase.</param>
/// <param name="BancaId">Identificador da banca.</param>
/// <param name="Nome">Citação da banca na configuração vigente.</param>
/// <param name="PodePresidir">Se a pessoa conduz o julgamento nessa banca, na presidência ou na vice-presidência.</param>
/// <param name="DecididoPorUmaPessoa">
/// Se, na configuração vigente, a banca decide o recurso por uma só pessoa, a que estiver com ele. Onde for assim, quem julga
/// também propõe e decide o recurso que assumiu, com ou sem a presidência.
/// </param>
public sealed record BancaDeRecursoDto(Guid FaseId, Guid BancaId, string Nome, bool PodePresidir, bool DecididoPorUmaPessoa);
