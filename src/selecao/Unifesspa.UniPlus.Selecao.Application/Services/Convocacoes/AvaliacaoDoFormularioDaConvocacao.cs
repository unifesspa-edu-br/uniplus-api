namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Domain.Entities;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Dados;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>O resultado da avaliação de um formulário de convocação e o contexto em que ela se fez.</summary>
internal sealed record AvaliacaoDaConvocacao(ContextoDaVersaoFixada Contexto, ResultadoDaAvaliacaoDaInscricao Resultado);

/// <summary>
/// Avalia o formulário de uma convocação na versão fixada pela chamada: a modalidade é a da convocação, o que foi respondido
/// na inscrição e nos formulários anteriores que alcançam este entra como já respondido, e só as respostas deste formulário
/// estão em preenchimento. No envio, as páginas dele contam como concluídas. A idade na data do envio, a faixa etária e a residência são
/// sempre as da inscrição, que é onde se perguntam o nascimento e o endereço residencial. A idade no envio da habilitação é a do primeiro
/// envio nesta convocação e, antes dele, a do dia da leitura ou do salvamento. O que a inscrição não gravou se calcula com a mesma data de
/// referência que a banca usa (ADR-0181).
/// </summary>
public sealed class AvaliacaoDoFormularioDaConvocacao(
    IPreenchimentoDaConvocacaoRepository preenchimentos, DatasDeReferenciaDasVersoesDivulgadas versoes)
{
    /// <summary>O que o formulário admite e as regras dele, na versão da chamada e para o curso da convocação.</summary>
    internal static Result<ContextoDaVersaoFixada> Contexto(FormularioDeUmaConvocacao pedido) => ContextoDaVersaoFixadaResolver.ParaAsOpcoes(
        pedido.Convocacao.Versao.Lida, pedido.Convocacao.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId, null, [pedido.Pedido.Formulario]);

    /// <summary>Lê o que os formulários anteriores guardaram e avalia as respostas em preenchimento diante disso.</summary>
    /// <param name="pedido">O formulário da convocação.</param>
    /// <param name="preenchimento">As respostas a avaliar.</param>
    /// <param name="envio">O instante da leitura, do rascunho ou do envio, de cujo dia dependem os limites de data.</param>
    /// <param name="cancellationToken">O cancelamento.</param>
    internal async Task<Result<AvaliacaoDaConvocacao>> AvaliarAsync(
        FormularioDeUmaConvocacao pedido, RespostasEmPreenchimento preenchimento, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        Result<ContextoDaVersaoFixada> contexto = Contexto(pedido);
        return contexto.IsFailure
            ? Result<AvaliacaoDaConvocacao>.Failure(contexto.Error!)
            : await AvaliarAsync(contexto.Value!, pedido, preenchimento, envio, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A mesma avaliação, com o contexto já lido.</summary>
    internal async Task<Result<AvaliacaoDaConvocacao>> AvaliarAsync(
        ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido, RespostasEmPreenchimento preenchimento, EnvioDasRespostas envio,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>> datas = await DatasDaInscricaoAsync(contexto, pedido, cancellationToken).ConfigureAwait(false);
        if (datas.IsFailure) return Result<AvaliacaoDaConvocacao>.Failure(datas.Error!);

        RespostasDosFormulariosAnteriores anteriores = await RespostasDosFormulariosAnteriores
            .LerAsync(pedido, preenchimentos, cancellationToken).ConfigureAwait(false);
        EnvioDasRespostas primeiroEnvio = await PrimeiroEnvioAsync(pedido, envio, cancellationToken).ConfigureAwait(false);
        Result<ResultadoDaAvaliacaoDaInscricao> resultado = AvaliacaoDaInscricaoPorOpcao.Avaliar(
            contexto, Entrada(contexto, pedido, preenchimento, (anteriores, Conhecidos(pedido, datas.Value!, primeiroEnvio), envio)));
        return resultado.IsFailure
            ? Result<AvaliacaoDaConvocacao>.Failure(resultado.Error!)
            : Result<AvaliacaoDaConvocacao>.Success(new AvaliacaoDaConvocacao(contexto, resultado.Value!));
    }

    // Os limites de data do formulário continuam contados do envio em curso: só a idade usa o dia do primeiro.
    private async Task<EnvioDasRespostas> PrimeiroEnvioAsync(
        FormularioDeUmaConvocacao pedido, EnvioDasRespostas envio, CancellationToken cancellationToken)
    {
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        DateTimeOffset? primeiro = IdadeNoEnvioDaHabilitacao.PrimeiroEnvio(
            pedido.Convocacao.Formularios.Select(static daChamada => daChamada.Formulario.Codigo.Valor).ToHashSet(StringComparer.Ordinal),
            situacoes.Where(situacao => situacao.ConvocacaoId == pedido.Convocacao.Convocacao.Id)
                .Select(static situacao => (situacao.FormularioCodigo, situacao.EnviadoEm)));
        return primeiro is { } instante ? envio with { Instante = instante } : envio;
    }

    // A data gravada na inscrição prevalece sobre as das versões, e a versão da chamada sem data nenhuma não cita dado que dependa dela:
    // nos dois casos, as outras versões não precisam ser lidas.
    private async Task<Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>> DatasDaInscricaoAsync(
        ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido, CancellationToken cancellationToken)
    {
        if (pedido.Inscricao.Formulario.ReferenciaDaFaixaEtaria is not null || contexto.DatasDeReferenciaDosDados.Count == 0)
            return Result<IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado>>.Success([]);

        DatasIntroduzidasPelasVersoes datas = await versoes.LerAsync(
            pedido.Inscricao.ProcessoSeletivoId, pedido.Convocacao.Versao.Congelada.NumeroVersao, cancellationToken).ConfigureAwait(false);
        return datas.ParaAInscricaoFixadaEm(pedido.Inscricao.Formulario.VersaoFormularioId);
    }

    private static EntradaDaAvaliacaoDaInscricao Entrada(
        ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido, RespostasEmPreenchimento preenchimento,
        (RespostasDosFormulariosAnteriores Anteriores, Dictionary<string, DadoResolvido> Conhecidos, EnvioDasRespostas Envio) lidos)
    {
        RespostasDosFormulariosAnteriores anteriores = lidos.Anteriores;
        FormularioDaInscricao enviado = pedido.Inscricao.Formulario;
        RespostasEmPreenchimento daInscricao = RespostasEmPreenchimento.Guardadas(enviado.Preenchimento);
        RespostasEmPreenchimento dosAnteriores = RespostasEmPreenchimento.Guardadas(anteriores.Guardado);
        return EntradaDaAvaliacaoDaInscricao.Montar(
            DerivadosDoSistemaInscricao.ComOsDerivados(
                Somados(anteriores.Definicoes, enviado.DefinicoesDasRespostas, contexto.Admitidas.Definicoes)),
            new(Somados(daInscricao.Respostas, dosAnteriores.Respostas, preenchimento.Respostas),
                Somados(daInscricao.Grupos, dosAnteriores.Grupos, preenchimento.Grupos),
                lidos.Conhecidos,
                PaginasConcluidas(contexto, pedido, preenchimento, anteriores),
                lidos.Envio,
                preenchimento.Apresentacoes));
    }

    // Em cada código, vale o último conjunto que o traz.
    private static Dictionary<string, T> Somados<T>(params ReadOnlySpan<IReadOnlyDictionary<string, T>> conjuntos)
    {
        Dictionary<string, T> somados = new(StringComparer.Ordinal);
        foreach (IReadOnlyDictionary<string, T> conjunto in conjuntos)
        {
            foreach ((string codigo, T valor) in conjunto)
            {
                somados[codigo] = valor;
            }
        }

        return somados;
    }

    private static Dictionary<string, DadoResolvido> Conhecidos(
        FormularioDeUmaConvocacao pedido, IReadOnlyList<DatasDeReferenciaDosDados.DataDoDado> datas, EnvioDasRespostas primeiroEnvio)
    {
        Dictionary<string, DadoResolvido> conhecidos = new(
            DerivadosDoSistemaInscricao.DaInscricaoEnviada(pedido.Inscricao.Formulario, datas,
                DerivadosDoSistema.Dependencias.Keys.ToHashSet(StringComparer.Ordinal)),
            StringComparer.Ordinal);
        conhecidos[ModalidadeDoCandidato.DadoDaConvocacao] = DadoResolvido.Resolvido(
            JsonSerializer.SerializeToElement(pedido.Convocacao.Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo));
        conhecidos[IdadeNoEnvioDaHabilitacao.Dado] =
            IdadeNoEnvioDaHabilitacao.Calcular(pedido.Inscricao.Formulario.Preenchimento.Respostas, primeiroEnvio);
        // Sem a verificação o dado não entra: a exigência que depende dele fica sem decisão, e nunca dispensada.
        if (pedido.Vinculo.Verificado is { } vinculo)
        {
            conhecidos[ExigenciasDoVinculoAtivo.CodigoDoDado] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(vinculo.PossuiVinculo));
        }

        return conhecidos;
    }

    // As páginas dos formulários anteriores contam como concluídas, e as do próprio, quando ele é enviado: pergunta facultativa
    // deixada em branco nelas não fica pendente. O código da página é o da definição do processo, que leva o do formulário.
    private static HashSet<string> PaginasConcluidas(ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido,
        RespostasEmPreenchimento preenchimento, RespostasDosFormulariosAnteriores anteriores)
    {
        IReadOnlyList<FormularioProcesso> concluidos =
            preenchimento.Concluido ? [.. anteriores.Formularios, pedido.Pedido.Formulario] : anteriores.Formularios;
        return contexto.Configuracao.Definicao.Paginas
            .Where(p => concluidos.Any(f => DefinicaoDoProcesso.EhDoFormulario(p.Codigo, f.Codigo)))
            .Select(static p => p.Codigo)
            .ToHashSet(StringComparer.Ordinal);
    }
}
