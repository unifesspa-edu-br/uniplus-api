namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Domain.Entities;
using Domain.Interfaces;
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
/// estão em preenchimento. No envio, as páginas dele contam como concluídas. A idade, a faixa etária e a residência são sempre as da
/// inscrição, que é onde se perguntam o nascimento e o endereço residencial.
/// </summary>
internal static class AvaliacaoDoFormularioDaConvocacao
{
    /// <summary>O que o formulário admite e as regras dele, na versão da chamada e para o curso da convocação.</summary>
    public static Result<ContextoDaVersaoFixada> Contexto(FormularioDeUmaConvocacao pedido) => ContextoDaVersaoFixadaResolver.DoEnvelope(
        pedido.Convocacao.Versao.Lida, pedido.Convocacao.Convocacao.GrupoDeVagasDeOrigem.OfertaCursoId, null, [pedido.Pedido.Formulario]);

    /// <summary>Lê o que os formulários anteriores guardaram e avalia as respostas em preenchimento diante disso.</summary>
    public static async Task<Result<AvaliacaoDaConvocacao>> AvaliarAsync(
        FormularioDeUmaConvocacao pedido, RespostasEmPreenchimento preenchimento,
        IPreenchimentoDaConvocacaoRepository preenchimentos, CancellationToken cancellationToken)
    {
        Result<ContextoDaVersaoFixada> contexto = Contexto(pedido);
        return contexto.IsFailure
            ? Result<AvaliacaoDaConvocacao>.Failure(contexto.Error!)
            : await AvaliarAsync(contexto.Value!, pedido, preenchimento, preenchimentos, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A mesma avaliação, com o contexto já lido. O dia do preenchimento, quando há, decide os limites de data.</summary>
    public static async Task<Result<AvaliacaoDaConvocacao>> AvaliarAsync(
        ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido, RespostasEmPreenchimento preenchimento,
        IPreenchimentoDaConvocacaoRepository preenchimentos, CancellationToken cancellationToken)
    {
        RespostasDosFormulariosAnteriores anteriores = await RespostasDosFormulariosAnteriores
            .LerAsync(pedido, preenchimentos, cancellationToken).ConfigureAwait(false);
        Result<ResultadoDaAvaliacaoDaInscricao> resultado = AvaliacaoDaInscricaoPorOpcao.Avaliar(
            contexto, Entrada(contexto, pedido, preenchimento, anteriores));
        return resultado.IsFailure
            ? Result<AvaliacaoDaConvocacao>.Failure(resultado.Error!)
            : Result<AvaliacaoDaConvocacao>.Success(new AvaliacaoDaConvocacao(contexto, resultado.Value!));
    }

    private static EntradaDaAvaliacaoDaInscricao Entrada(
        ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido, RespostasEmPreenchimento preenchimento,
        RespostasDosFormulariosAnteriores anteriores)
    {
        FormularioDaInscricao enviado = pedido.Inscricao.Formulario;
        RespostasEmPreenchimento daInscricao = RespostasEmPreenchimento.Guardadas(enviado.Preenchimento);
        RespostasEmPreenchimento dosAnteriores = RespostasEmPreenchimento.Guardadas(anteriores.Guardado);
        return EntradaDaAvaliacaoDaInscricao.Montar(
            DerivadosDoSistemaInscricao.ComOsDerivados(
                Somados(anteriores.Definicoes, enviado.DefinicoesDasRespostas, contexto.Admitidas.Definicoes)),
            new(Somados(daInscricao.Respostas, dosAnteriores.Respostas, preenchimento.Respostas),
                Somados(daInscricao.Grupos, dosAnteriores.Grupos, preenchimento.Grupos),
                Conhecidos(contexto, pedido),
                PaginasConcluidas(contexto, pedido, preenchimento, anteriores),
                preenchimento.Envio,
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

    private static Dictionary<string, DadoResolvido> Conhecidos(ContextoDaVersaoFixada contexto, FormularioDeUmaConvocacao pedido)
    {
        Dictionary<string, DadoResolvido> conhecidos = new(
            DerivadosDoSistemaInscricao.DaInscricaoEnviada(pedido.Inscricao.Formulario, contexto.DatasDeReferenciaDosDados,
                DerivadosDoSistema.Dependencias.Keys.ToHashSet(StringComparer.Ordinal)),
            StringComparer.Ordinal);
        conhecidos[AvaliacaoDaInscricao.DadoDaModalidadeDaConvocacao] = DadoResolvido.Resolvido(
            JsonSerializer.SerializeToElement(pedido.Convocacao.Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo));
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
