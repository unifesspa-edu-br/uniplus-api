namespace Unifesspa.UniPlus.Selecao.Application.Services.MarcacoesDaConferencia;

using AnaliseDosCadastros;

using Commands.AnaliseDosCadastros;
using Commands.ComposicaoDasBancas;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ValueObjects;

using DTOs.AnaliseDosCadastros;

using Kernel.Results;

using Services.AtribuicaoDosCadastros;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>Trava processo, banca, designação e cadastro, confere o estado e as versões, e grava o rascunho.</summary>
public sealed class GravacaoDasMarcacoes(TravasDoCadastro travas, ConferenciaDoEstadoDoCadastro conferencia,
    IRascunhosDaConferenciaRepository rascunhos, EnviosDaInscricao envios, AutoriaDoAto autoria, IUnitOfWork unidade)
{
    internal async Task<Result<RascunhoGravadoDto>> GravarAsync(GravarRascunhoDaConferenciaCommand command,
        CadastroLidoAntesDasTravas lido, MarcacoesPreparadas? preparadas, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = autoria.Autora();
        await travas.TomarAsync(command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, pessoa, cancellationToken)
            .ConfigureAwait(false);
        Result<CadastroLiberado> liberado = await conferencia.ConferirAsync(
            new(command.ProcessoSeletivoId, command.AtoAutorizado, command.AvaliacaoId, command.Precondicao, command.VersaoDasMarcacoes),
            new(lido.Encaminhamento, await lido.RelerAsync(envios, cancellationToken).ConfigureAwait(false), null),
            pessoa, autoria.Agora(), cancellationToken).ConfigureAwait(false);
        // A conferência só libera o cadastro cujos documentos foram lidos, e só esses têm marcações preparadas.
        return liberado.IsFailure
            ? Result<RascunhoGravadoDto>.ValidationFailure(liberado.Errors)
            : await GravarSobAsTravasAsync(command, liberado.Value!.Avaliacao, preparadas!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<RascunhoGravadoDto>> GravarSobAsTravasAsync(GravarRascunhoDaConferenciaCommand command,
        AvaliacaoDaConvocacao avaliacao, MarcacoesPreparadas preparadas, CancellationToken cancellationToken)
    {
        RascunhoDaConferencia? salvo = await rascunhos
            .ObterParaGravarAsync(avaliacao.AtribuicaoVigenteId!.Value, cancellationToken).ConfigureAwait(false);
        if (AlteradoEmOutraAba(command, preparadas, salvo is null ? null : rascunhos.VersaoDe(salvo)))
        {
            return Result<RascunhoGravadoDto>.Failure(ConferenciaDaBancaErrors.AlteradaEmOutraAba());
        }

        return preparadas.Mudanca.IsFailure
            ? Result<RascunhoGravadoDto>.ValidationFailure(preparadas.Mudanca.Errors)
            : await SalvarAsync(avaliacao, salvo, preparadas, cancellationToken).ConfigureAwait(false);
    }

    // O pedido foi aplicado sobre o que se leu antes das travas: se isso mudou, nada vale. Fora a repetição do que já está gravado, quem
    // pede precisa ter visto o que está salvo, e a aba desatualizada se recusa antes do conteúdo.
    private static bool AlteradoEmOutraAba(GravarRascunhoDaConferenciaCommand command, MarcacoesPreparadas preparadas, string? salva) =>
        salva != preparadas.VersaoLida || (!RepeteOSalvo(preparadas) && command.VersaoDasMarcacoes != salva);

    private static bool RepeteOSalvo(MarcacoesPreparadas preparadas) => preparadas.Mudanca is { IsSuccess: true, Value.Mudou: false };

    // A rota não tem chave de idempotência: o conflito de concorrência sobe e o middleware central o responde (ADR-0119).
    private async Task<Result<RascunhoGravadoDto>> SalvarAsync(AvaliacaoDaConvocacao avaliacao, RascunhoDaConferencia? salvo,
        MarcacoesPreparadas preparadas, CancellationToken cancellationToken)
    {
        // O pedido que não muda nada responde o que está salvo, sem gravar.
        if (preparadas.Cifrado is null)
        {
            return Result<RascunhoGravadoDto>.Success(new(preparadas.VersaoLida, preparadas.GravadoEm, preparadas.SemMarcacao()));
        }

        DateTimeOffset instante = autoria.Agora();
        RascunhoDaConferencia rascunho = salvo ?? Novo(avaliacao, preparadas, instante);
        salvo?.Regravar(preparadas.Cifrado!, instante);
        await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<RascunhoGravadoDto>.Success(new(rascunhos.VersaoDe(rascunho), rascunho.GravadoEm, preparadas.SemMarcacao()));
    }

    private RascunhoDaConferencia Novo(AvaliacaoDaConvocacao avaliacao, MarcacoesPreparadas preparadas, DateTimeOffset instante)
    {
        RascunhoDaConferencia novo = RascunhoDaConferencia.Criar(
            preparadas.Mudanca.Value!.Conteudo.RascunhoId, avaliacao, preparadas.Cifrado!, instante);
        rascunhos.Adicionar(novo);
        return novo;
    }
}
