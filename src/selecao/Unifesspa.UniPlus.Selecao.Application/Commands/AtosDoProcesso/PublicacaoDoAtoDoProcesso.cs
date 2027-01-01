namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs;

using ProcessosSeletivos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Publicacoes.Contracts;

/// <summary>
/// Publica o documento avulso ou o item do edital já conferido: grava o registro do ato do processo, o prazo de recurso
/// que ele abre, o que sustenta cada resultado que ele publica e a entrada do ato na divulgação do certame, entrega o ato
/// à porta de escrita do registro central e salva tudo numa gravação só, que enfileira a cópia dos documentos ao acervo na
/// mesma transação (ADR-0170).
/// </summary>
/// <remarks>
/// <para>
/// <b>Idempotência.</b> Vem da <c>Idempotency-Key</c> do endpoint: o <c>AtoId</c> é decidido a cada
/// requisição e fica no registro do ato.
/// </para>
/// <para>
/// <b>Campos que o documento não declara.</b> O órgão é a sigla da unidade administradora do processo no documento avulso e a
/// da unidade da fase no item do edital; a série de numeração é o próprio tipo do ato e o ano é o da data que o documento declara. A unidade e
/// o identificador do processo na chave do documento no acervo são os da versão divulgada, gravados no
/// registro porque a chave não muda depois de publicada.
/// </para>
/// </remarks>
public sealed class PublicacaoDoAtoDoProcesso(
    IAtoDoProcessoRepository atoDoProcessoRepository,
    IPrazoDeRecursoRepository prazoDeRecursoRepository,
    IPublicacoesDoCalculoRepository publicacoesDoCalculo,
    IResultadosDasAvaliacoesRepository resultadosDasAvaliacoesRepository,
    IJulgamentosDoDefinitivoRepository julgamentosDoDefinitivo,
    IRegistroDeAtoNormativo registroCentralDeAtos,
    IUnitOfWork unitOfWork)
{
    internal async Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> PublicarAsync(
        AtoAPublicar ato,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ato);

        Result<AtoDoProcesso> registrado = await RegistrarSemGravarAsync(ato, cancellationToken).ConfigureAwait(false);

        if (registrado.IsFailure)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return (Result<AtoPublicadoDto>.ValidationFailure(registrado.Errors), []);
        }

        return await GravarPublicacaoAsync(ato, registrado.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<(Result<AtoPublicadoDto> Resposta, IEnumerable<object> Eventos)> GravarPublicacaoAsync(
        AtoAPublicar ato,
        AtoDoProcesso atoDoProcesso,
        CancellationToken cancellationToken)
    {
        Result gravado = await SalvarAsync(atoDoProcesso, cancellationToken).ConfigureAwait(false);

        return gravado.IsFailure
            ? (Result<AtoPublicadoDto>.ValidationFailure(gravado.Errors), [])
            : (Result<AtoPublicadoDto>.Success(new AtoPublicadoDto(atoDoProcesso.Id)), [new CopiarDocumentosDoAtoAoAcervo(ato.Dados.ProcessoSeletivoId, atoDoProcesso.Id)]);
    }

    /// <summary>
    /// Registra o ato no processo e no registro central e abre a sua entrada na divulgação, sem gravar. Quem grava também
    /// descarta as alterações quando o registro é recusado.
    /// </summary>
    internal async Task<Result<AtoDoProcesso>> RegistrarSemGravarAsync(
        AtoAPublicar ato, CancellationToken cancellationToken)
    {
        Result<AtoDoProcesso> registrado = await RegistrarAsync(ato, cancellationToken).ConfigureAwait(false);

        return registrado.IsFailure
            ? registrado
            : await RegistrarNoCentralAsync(ato, registrado.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<AtoDoProcesso>> RegistrarNoCentralAsync(
        AtoAPublicar ato,
        AtoDoProcesso atoDoProcesso,
        CancellationToken cancellationToken)
    {
        Result aceito = await registroCentralDeAtos
            .RegistrarAsync(AtoPublicadoPeloProcesso.DoAtoSemVersao(ato, atoDoProcesso), cancellationToken)
            .ConfigureAwait(false);
        if (aceito.IsFailure)
        {
            return Result<AtoDoProcesso>.ValidationFailure(aceito.Errors);
        }

        ato.Processo.Divulgado.AbrirEntradaDoAto(atoDoProcesso.ParaDivulgar(null));
        return Result<AtoDoProcesso>.Success(atoDoProcesso);
    }

    private async Task<Result> SalvarAsync(
        AtoDoProcesso atoDoProcesso, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (Traduzir(excecao, atoDoProcesso) is { } recusa)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(recusa);
        }
    }

    /// <summary>A recusa que corresponde ao conflito que a gravação do ato de uma chamada encontrou; nula quando não é do ato.</summary>
    internal DomainError? TraduzirConflitoDaChamada(Exception excecao) =>
        ConflitoNaGravacaoDoAtoDoProcesso.TraduzirDaChamada(ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao))
            ?? registroCentralDeAtos.TraduzirConflitoDaGravacao(excecao);

    // A Seleção reconhece o que é dela, e a porta, o que é do registro central: quem não reconhece propaga.
    private DomainError? Traduzir(Exception excecao, AtoDoProcesso atoDoProcesso) =>
        ConflitoNaGravacaoDoAtoDoProcesso.Traduzir(ConstraintVioladaNaGravacao.NomeDaConstraintViolada(excecao), atoDoProcesso)
            ?? registroCentralDeAtos.TraduzirConflitoDaGravacao(excecao);

    private async Task<Result<AtoDoProcesso>> RegistrarAsync(
        AtoAPublicar ato, CancellationToken cancellationToken)
    {
        AtoDoProcesso versaoDivulgada = await VersaoDivulgadaAsync(ato, cancellationToken).ConfigureAwait(false);
        Result<AtoDoProcesso> registrado = AtoDoProcesso.Registrar(NovoAtoDe(ato, versaoDivulgada), ato.PublicadoEm);
        if (registrado.IsSuccess)
        {
            await atoDoProcessoRepository.AdicionarAsync(registrado.Value!, cancellationToken).ConfigureAwait(false);
            AbrirPrazo(ato.Prazo, registrado.Value!);
            LigarAoCalculo(ato, registrado.Value!);
            GuardarResultados(ato, registrado.Value!.Id);
            GuardarJulgamentos(ato, registrado.Value.Id);
        }

        return registrado;
    }

    private void GuardarJulgamentos(AtoAPublicar ato, Guid atoId)
    {
        if (ato.JulgamentosCompostos.Count == 0) return;
        Guid? chamadaId = ato.PublicacaoDoItem?.Contexto?.ChamadaId;
        julgamentosDoDefinitivo.AdicionarVarios([.. ato.JulgamentosCompostos.Select(julgamento =>
            JulgamentoDoDefinitivo.Criar(atoId, ato.Dados.ProcessoSeletivoId, chamadaId, julgamento.InscricaoId, julgamento.JulgamentoId))]);
    }

    private void AbrirPrazo(PrazoAAbrir? prazo, AtoDoProcesso ato)
    {
        if (prazo is not null)
        {
            prazoDeRecursoRepository.Adicionar(PrazoDeRecurso.Abrir(ato, prazo.VersaoConfiguracaoId, prazo.Periodo));
        }
    }

    private void LigarAoCalculo(AtoAPublicar ato, AtoDoProcesso registrado)
    {
        if (ato.Calculo is { } calculo)
        {
            publicacoesDoCalculo.Adicionar(PublicacaoDoCalculo.Registrar(registrado, calculo.CalculoId, calculo.Item));
        }

        if (ato.CalculoDoAtoCorrigido is { } doAtoCorrigido)
        {
            publicacoesDoCalculo.Adicionar(PublicacaoDoCalculo.Repetir(registrado, doAtoCorrigido));
        }
    }

    private void GuardarResultados(AtoAPublicar ato, Guid atoId)
    {
        ResultadoDaAvaliacao[] resultados =
        [
            .. ato.Resultados.Select(resultado => resultado.ParecerId is { } parecerId
                ? ResultadoDaAvaliacao.DoParecerVigente(atoId, resultado.AvaliacaoId, parecerId)
                : ResultadoDaAvaliacao.DaFaltaVigente(atoId, resultado.AvaliacaoId, resultado.PresencaId!.Value)),
            .. ato.SemEnvio.Select(convocacao => ResultadoDaAvaliacao.DeQuemNaoEnviou(atoId, convocacao)),
        ];
        if (resultados.Length > 0)
        {
            resultadosDasAvaliacoesRepository.AdicionarVarios(resultados);
        }
    }

    private async Task<AtoDoProcesso> VersaoDivulgadaAsync(
        AtoAPublicar ato, CancellationToken cancellationToken)
    {
        Guid atoCriadorId = ato.Processo.Divulgado.AtoCriadorId;

        return await atoDoProcessoRepository.ObterComAnexosAsync(atoCriadorId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                $"A divulgação do processo {ato.Dados.ProcessoSeletivoId} aponta para o ato {atoCriadorId}, que não tem registro do ato do processo.");
    }

    private static NovoAtoDoProcesso NovoAtoDe(AtoAPublicar ato, AtoDoProcesso versaoDivulgada) =>
        IdentidadeDoNovoAto(ato, versaoDivulgada) with
        {
            PublicacaoDoItem = ato.PublicacaoDoItem,
            PreliminaresDoDefinitivo = ato.PreliminaresDoDefinitivo,
            AtoCorrigidoId = ato.Dados.AtoCorrigidoId,
            MotivoDaCorrecao = ato.Dados.MotivoDaCorrecao,
            PoliticaDeDivulgacaoConfirmadaPorContaId = ato.PoliticaConfirmadaPorContaId,
        };

    private static NovoAtoDoProcesso IdentidadeDoNovoAto(AtoAPublicar ato, AtoDoProcesso versaoDivulgada) =>
        new(
            AtoId: Guid.CreateVersion7(ato.PublicadoEm),
            ProcessoSeletivoId: ato.Dados.ProcessoSeletivoId,
            TipoCodigo: ato.Tipo.Codigo,
            TipoNome: ato.Tipo.Nome,
            Numero: ato.Dados.Numero,
            DataDoAto: ato.DataDoAto,
            Assinante: ato.Assinante,
            IdentificadorNoEnderecoWebDaUnidadeAdministradora: versaoDivulgada.IdentificadorNoEnderecoWebDaUnidadeAdministradora,
            IdentificadorLegivelDoProcesso: versaoDivulgada.IdentificadorLegivelDoProcesso,
            DocumentoPrincipalId: ato.Documentos.Principal.Id,
            Anexos: [.. ato.Documentos.Anexos.Select(static a => new AnexoDeclarado(a.Documento.Id, a.Nome))]);

}
