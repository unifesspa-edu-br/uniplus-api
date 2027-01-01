namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using ConfirmacaoDoEmail;

using Domain.Entities;
using Domain.Errors;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;

/// <summary>
/// Confere o envio de um formulário de convocação antes de qualquer gravação. As recusas saem juntas, nesta ordem: o prazo; o
/// envio já feito por outra convocação; o cadastro em análise; a forma, o endereço e os valores; as de quem envia, dos documentos e
/// dos aceites; os obrigatórios, os termos e os municípios; a exigência que falta dado para decidir; e o endereço sem confirmação,
/// quando ela é obrigatória. O Geo fora do ar só responde quando não há outra recusa.
/// </summary>
public sealed class ConferenciaDoEnvioDaConvocacao(
    AberturaDoPreenchimentoDaConvocacao abertura, ConferenciaDasRespostasDoEnvio conferencia,
    ArquivosDoFormularioDaConvocacao arquivos, AvaliacaoDoFormularioDaConvocacao avaliacaoDoFormulario,
    ExigenciaDoEmailConfirmado emailConfirmado, CadastroEmAnaliseNaConvocacao emAnalise)
{
    internal async Task<Result<EnvioConferidoDaConvocacao>> ConferirAsync(
        FormularioDeUmaConvocacao pedido, RascunhoDaConvocacaoRequest recebido, IUserContext userContext, CancellationToken cancellationToken)
    {
        Result<PreenchimentoAbertoDaConvocacao> aberto = await abertura.AbrirAsync(pedido, userContext, cancellationToken).ConfigureAwait(false);
        if (aberto.IsFailure)
        {
            return Result<EnvioConferidoDaConvocacao>.ValidationFailure(aberto.Errors);
        }

        PreenchimentoAbertoDaConvocacao comAAnalise = await ComAAnaliseAsync(aberto.Value!, cancellationToken).ConfigureAwait(false);
        Result<CorpoDoRascunho> corpo = CorpoDoRascunho.De(recebido.Respostas, recebido.Grupos, recebido.Aceites);
        return corpo.IsFailure
            ? Interrompido(comAAnalise, corpo.Errors)
            : await ConferirRespostasAsync(comAAnalise, corpo.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<PreenchimentoAbertoDaConvocacao> ComAAnaliseAsync(
        PreenchimentoAbertoDaConvocacao aberto, CancellationToken cancellationToken)
    {
        FormularioDeUmaConvocacao pedido = aberto.Pedido;
        FormularioDaChamada[] enviados = aberto.Preenchimento.EnviadoNestaConvocacao ? [pedido.Pedido] : [];
        IReadOnlySet<string> fechados = await emAnalise
            .FechadosAsync(pedido.Inscricao.Id, pedido.Convocacao, enviados, cancellationToken).ConfigureAwait(false);
        return aberto with { CadastroEmAnalise = fechados.Count > 0 };
    }

    // Duas pessoas com o mesmo identificador impedem avaliar o que cada uma respondeu.
    private async Task<Result<EnvioConferidoDaConvocacao>> ConferirRespostasAsync(
        PreenchimentoAbertoDaConvocacao aberto, CorpoDoRascunho corpo, CancellationToken cancellationToken)
    {
        RespostasAdmitidas admitidas = aberto.Contexto.Admitidas;
        RespostasDoEnvio respostas = ConferenciaDasRespostasDoEnvio.Receber(
            aberto.Preenchimento.Conteudo.Preenchimento, aberto.ComONumeroDaCinDoTitular(corpo), admitidas);
        if (respostas.Recusas.Any(static r => r.Error.Code == InscricaoErrorCodes.GrupoIdDuplicado))
        {
            return Interrompido(aberto, respostas.Recusas);
        }

        ConferenciaDosEnderecos endereco = await conferencia.ConferirEnderecosAsync(respostas, admitidas, cancellationToken).ConfigureAwait(false);
        return await AvaliarAsync(new EnvioEmConferencia(aberto, respostas, endereco), cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnvioConferidoDaConvocacao>> AvaliarAsync(EnvioEmConferencia envio, CancellationToken cancellationToken)
    {
        PreenchimentoAbertoDaConvocacao aberto = envio.Aberto;
        ArquivosLidosDaConvocacao lidos = await arquivos.CarregarNoInstanteAsync(aberto.Pedido, aberto.Envio, cancellationToken).ConfigureAwait(false);
        Result<AvaliacaoDaConvocacao> avaliacao = await avaliacaoDoFormulario.AvaliarAsync(
            aberto.Contexto, aberto.Pedido, envio.ParaAvaliar(lidos.Arquivos), lidos.Envio, cancellationToken).ConfigureAwait(false);
        return avaliacao.IsFailure
            ? Interrompido(aberto, [.. envio.Respostas.Recusas, .. avaliacao.Errors])
            : await ConcluirAsync(envio, lidos, avaliacao.Value!.Resultado, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<EnvioConferidoDaConvocacao>> ConcluirAsync(EnvioEmConferencia envio, ArquivosLidosDaConvocacao lidos,
        ResultadoDaAvaliacaoDaInscricao avaliacao, CancellationToken cancellationToken)
    {
        ResultadoDaConferenciaDosMunicipios municipios = await conferencia.ConferirValoresEMunicipiosAsync(
            envio.Respostas, envio.Aberto.Contexto, avaliacao.Formulario, cancellationToken).ConfigureAwait(false);
        EnvioConferidoDaConvocacao conferido = new(
            envio, lidos.Arquivos.ParaOEnvio(avaliacao.Documentos, PessoasAvaliadas(avaliacao)), DoFormulario(lidos), avaliacao, municipios);
        AcrescentarRecusas(conferido);
        envio.Respostas.Recusas.AddRange(await emailConfirmado
            .RecusasAsync(envio.Aberto.Pedido, envio.Respostas, avaliacao.Formulario, cancellationToken).ConfigureAwait(false));
        return Decidir(conferido);
    }

    private static void AcrescentarRecusas(EnvioConferidoDaConvocacao envio)
    {
        (PreenchimentoAbertoDaConvocacao aberto, RespostasDoEnvio respostas) = (envio.Entrada.Aberto, envio.Entrada.Respostas);
        ContextoDaVersaoFixada contexto = aberto.Contexto;
        DependenciaDoGeo? dependencia = ConferenciaDasRespostasDoEnvio.DependenciaDoGeoForaDoAr(
            respostas, contexto, DerivadosCalculados.Nenhum, envio.Entrada.Endereco);
        IReadOnlyList<FieldError> proprias = aberto.Preenchimento.RecusasDoEnvio(
            envio.Recebido(), contexto.Admitidas, envio.Apuracao(), envio.Arquivos.EmVerificacao());
        ConferenciaDasRespostasDoEnvio.Concluir(
            respostas, proprias, contexto, envio.Avaliacao.Formulario, envio.Municipios, dependencia, aberto.Envio.Dia);
        respostas.Recusas.AddRange(ExigenciasSemDecisao.Recusas(contexto.Configuracao, envio.Avaliacao, respostas.Recusas));
    }

    private static Result<EnvioConferidoDaConvocacao> Decidir(EnvioConferidoDaConvocacao envio)
    {
        IReadOnlyList<FieldError> recusas = [.. RecusasDoMomento(envio.Entrada.Aberto), .. envio.Entrada.Respostas.Recusas];
        if (recusas.Count > 0)
        {
            return Result<EnvioConferidoDaConvocacao>.ValidationFailure(recusas);
        }

        return (envio.Entrada.Endereco.GeoIndisponivel ?? envio.Municipios.GeoIndisponivel) is { } indisponivel
            ? Result<EnvioConferidoDaConvocacao>.Failure(indisponivel)
            : Result<EnvioConferidoDaConvocacao>.Success(envio);
    }

    // O momento não depende do corpo nem da avaliação, e por isso sai mesmo quando eles não se conferem.
    private static Result<EnvioConferidoDaConvocacao> Interrompido(PreenchimentoAbertoDaConvocacao aberto, IReadOnlyList<FieldError> recusas) =>
        Result<EnvioConferidoDaConvocacao>.ValidationFailure([.. RecusasDoMomento(aberto), .. recusas]);

    private static IReadOnlyList<FieldError> RecusasDoMomento(PreenchimentoAbertoDaConvocacao aberto) =>
        aberto.Preenchimento.RecusasDoMomentoDoEnvio(aberto.Momento);

    // As pessoas de todos os grupos avaliados: o documento pode se repetir pelas da inscrição ou de outro formulário.
    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> PessoasAvaliadas(ResultadoDaAvaliacaoDaInscricao avaliacao) =>
        avaliacao.Formulario.Grupos.ToDictionary(static g => g.Codigo,
            static g => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)[.. g.Ocorrencias.Select(static o =>
                new OcorrenciaDeGrupoInscricao(o.Id, new Dictionary<string, System.Text.Json.JsonElement>()))], StringComparer.Ordinal);

    // A convocação pode ter enviado outros formulários: a correção pendente deles não se aplica neste envio.
    private static CorrecoesDaInscricao DoFormulario(ArquivosLidosDaConvocacao lidos)
    {
        string formulario = lidos.Preenchimento.Formulario.Codigo.Valor;
        CorrecoesDaInscricao correcoes = lidos.Preenchimento.Correcoes;
        return correcoes.SomenteDosFormularios(correcoes.RecebeCorrecao(formulario) ? [formulario] : []);
    }
}
