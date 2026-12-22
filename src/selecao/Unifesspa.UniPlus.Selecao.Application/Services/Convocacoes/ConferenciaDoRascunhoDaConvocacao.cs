namespace Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

using System.Text.Json;

using Domain.Entities;
using Domain.Interfaces;
using Domain.Services;
using Domain.ValueObjects;

using DTOs;

using Inscricoes;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Regras.Formularios;

/// <summary>
/// Confere o que a pessoa convocada quer guardar e devolve o preenchimento já com as respostas. O prazo, o formulário já
/// enviado e as recusas das respostas saem juntos. O instante se lê aqui, depois de o processo estar travado.
/// </summary>
public sealed class ConferenciaDoRascunhoDaConvocacao(
    IPreenchimentoDaConvocacaoRepository preenchimentos, ConferenciaDoEnderecoDaInscricao conferenciaDoEndereco, RelogioDoEnvio relogio)
{
    public async Task<Result<PreenchimentoDaConvocacao>> ConferirAsync(
        FormularioDeUmaConvocacao pedido, RascunhoDaConvocacaoRequest recebido, IUserContext userContext, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        ArgumentNullException.ThrowIfNull(recebido);
        ArgumentNullException.ThrowIfNull(userContext);
        Result<EnvioDasRespostas> envio = relogio.Agora();
        Result<ContextoDaVersaoFixada> contexto = AvaliacaoDoFormularioDaConvocacao.Contexto(pedido);
        if (envio.IsFailure || contexto.IsFailure)
        {
            return Result<PreenchimentoDaConvocacao>.ValidationFailure([.. envio.Errors, .. contexto.Errors]);
        }

        Rascunho rascunho = await AbrirAsync(pedido, contexto.Value!, envio.Value!, userContext, cancellationToken).ConfigureAwait(false);
        return await ConferirAsync(rascunho, recebido, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Rascunho> AbrirAsync(
        FormularioDeUmaConvocacao pedido, ContextoDaVersaoFixada contexto, EnvioDasRespostas envio, IUserContext userContext, CancellationToken cancellationToken)
    {
        string formulario = pedido.Pedido.Formulario.Codigo.Valor;
        PreenchimentoDoCandidato guardado = await preenchimentos.ObterConteudoAsync(
            pedido.Inscricao.Id, [formulario], pedido.Convocacao.Convocacao.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SituacaoDoPreenchimentoDaConvocacao> situacoes = await preenchimentos
            .ListarSituacoesAsync(pedido.Inscricao.Id, cancellationToken).ConfigureAwait(false);
        RespostasAdmitidas admitidas = contexto.Admitidas with
        {
            NomeCivilDoLogin = userContext.NomeCompleto,
            NomeSocialDoLogin = userContext.NomeSocial,
        };
        return new(pedido, contexto with { Admitidas = admitidas }, envio,
            PreenchimentoDaConvocacao.Abrir(pedido.Inscricao, Convocacao(pedido.Convocacao), formulario, guardado, situacoes, admitidas));
    }

    private static ConvocacaoDoPreenchimento Convocacao(ConvocacaoDaPessoa convocacao) => new(
        convocacao.Convocacao.Id, convocacao.Convocacao.VersaoConfiguracaoId, convocacao.Convocacao.FaseChave,
        new(convocacao.Convocacao.GrupoDeVagasDeOrigem.ModalidadeCodigo, convocacao.Convocacao.GrupoDeVagasDeOrigem.ModalidadeNome));

    // O corpo que não se lê, ou a pessoa sem identificador próprio, impede avaliar as respostas; o prazo e o envio, não.
    private async Task<Result<PreenchimentoDaConvocacao>> ConferirAsync(
        Rascunho rascunho, RascunhoDaConvocacaoRequest recebido, CancellationToken cancellationToken)
    {
        Result<CorpoDoRascunho> corpo = CorpoDoRascunho.De(recebido.Respostas, recebido.Grupos, recebido.Aceites);
        IReadOnlyList<FieldError> doCorpo = corpo.IsFailure
            ? corpo.Errors
            : PreenchimentoDoCandidato.RecusasDaIdentidadeDasOcorrencias(corpo.Value!.Grupos, rascunho.Contexto.Admitidas);
        IReadOnlyList<FieldError> recusas = doCorpo.Count > 0
            ? [.. rascunho.Preenchimento.RecusasDoMomento(rascunho.Momento), .. doCorpo]
            : await RecusasAoSalvarAsync(rascunho, corpo.Value!, cancellationToken).ConfigureAwait(false);
        return recusas.Count > 0
            ? Result<PreenchimentoDaConvocacao>.ValidationFailure(recusas)
            : Result<PreenchimentoDaConvocacao>.Success(rascunho.Preenchimento);
    }

    private async Task<IReadOnlyList<FieldError>> RecusasAoSalvarAsync(Rascunho rascunho, CorpoDoRascunho corpo, CancellationToken cancellationToken)
    {
        corpo = ComONumeroDaCinDoTitular(rascunho, corpo);
        Result<AvaliacaoDaConvocacao> avaliacao = await AvaliarAsync(rascunho, corpo, cancellationToken).ConfigureAwait(false);
        if (avaliacao.IsFailure)
        {
            return [.. rascunho.Preenchimento.RecusasDoMomento(rascunho.Momento), .. avaliacao.Errors];
        }

        List<FieldError> recusas = RecusasDasRespostas(rascunho, corpo, avaliacao.Value!.Resultado.Formulario);
        recusas.AddRange(await RecusasDosEnderecosAsync(corpo, rascunho.Contexto.Admitidas, recusas, cancellationToken).ConfigureAwait(false));
        return recusas;
    }

    private static CorpoDoRascunho ComONumeroDaCinDoTitular(Rascunho rascunho, CorpoDoRascunho corpo) => corpo with
    {
        Respostas = NumeroDaCinDoTitular.Aplicar(corpo.Respostas, rascunho.Preenchimento.Conteudo.Preenchimento.Respostas,
            rascunho.Contexto.Admitidas, rascunho.Pedido.Inscricao.Titular),
    };

    // As restrições se conferem sobre o que ficaria guardado; o tipo e as opções, só no que foi recebido, porque a resposta
    // guardada que deixou de ser opção na versão da chamada vale como não respondida.
    private static List<FieldError> RecusasDasRespostas(Rascunho rascunho, CorpoDoRascunho corpo, AvaliacaoFormulario formulario)
    {
        PreenchimentoDoCandidato recebido = PreenchimentoDoCandidato
            .ParaValidacao(OpcoesDeCursoDaInscricao.Reidratar(null, null), corpo.Respostas, corpo.Grupos, corpo.Aceites)
            .ComAvaliacao(formulario);
        Result salvo = rascunho.Preenchimento.SalvarRascunho(recebido, rascunho.Contexto.Admitidas, rascunho.Momento);
        List<FieldError> recusas = [.. salvo.Errors
            .Concat(RecusasDasRespostasDoRascunho.Conferir(corpo.Respostas, corpo.Grupos, rascunho.Contexto, formulario, rascunho.Envio.Dia))
            .Distinct()];
        return [.. recusas.Where(recusa => ConferenciaDoEnvioDaInscricao.ManterRecusa(recusa, recusas))];
    }

    private Task<Result<AvaliacaoDaConvocacao>> AvaliarAsync(Rascunho rascunho, CorpoDoRascunho corpo, CancellationToken cancellationToken)
    {
        RespostasAdmitidas admitidas = rascunho.Contexto.Admitidas;
        Dictionary<string, JsonElement> respostas = corpo.Respostas.Where(r => admitidas.DoNivelSuperior.Contains(r.Key))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = corpo.Grupos.Where(g => admitidas.SubitensPorGrupo.ContainsKey(g.Key))
            .ToDictionary(static g => g.Key, static g => g.Value, StringComparer.Ordinal);
        RespostasEmPreenchimento emPreenchimento = RespostasEmPreenchimento.NaTela(
            rascunho.Preenchimento.Conteudo.Preenchimento, respostas, InscricaoRequestMapper.ParaAvaliacao(grupos));
        return AvaliacaoDoFormularioDaConvocacao.AvaliarAsync(
            rascunho.Contexto, rascunho.Pedido, emPreenchimento with { Envio = rascunho.Envio }, preenchimentos, cancellationToken);
    }

    // Só o endereço que ninguém recusou se confere no Geo. Com o Geo fora do ar, a conferência fica para o envio.
    private async Task<IReadOnlyList<FieldError>> RecusasDosEnderecosAsync(
        CorpoDoRascunho corpo, RespostasAdmitidas admitidas, List<FieldError> recusas, CancellationToken cancellationToken)
    {
        Dictionary<string, JsonElement> aceitas = corpo.Respostas
            .Where(r => !recusas.Exists(recusa => recusa.Field == r.Key || recusa.Field?.StartsWith(r.Key + ".", StringComparison.Ordinal) == true))
            .ToDictionary(static r => r.Key, static r => r.Value, StringComparer.Ordinal);
        ConferenciaDosEnderecos conferencia = await conferenciaDoEndereco
            .ConferirAsync(aceitas, admitidas, aoEnviar: false, cancellationToken).ConfigureAwait(false);
        return conferencia.Recusas;
    }

    private sealed record Rascunho(
        FormularioDeUmaConvocacao Pedido, ContextoDaVersaoFixada Contexto, EnvioDasRespostas Envio, PreenchimentoDaConvocacao Preenchimento)
    {
        public MomentoDoRascunho Momento => new(Pedido.Pedido.Prazo, Envio.Instante, Envio.Fuso);
    }
}
