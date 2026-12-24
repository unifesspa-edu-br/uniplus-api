namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Trava processo, banca, designação de quem devolve e cadastro, confere o estado e grava a devolução.</summary>
public sealed class DevolucaoDoCadastro(TravasDoCadastro travas, ConferenciaDaDevolucao conferencia, GravacaoDaDevolucao gravacao,
    EnviosDaInscricao envios, AutoriaDoAto autoria)
{
    internal async Task<Result<CadastroDevolvidoDto>> DevolverAsync(DevolverCadastroCommand command, CadastroLidoParaADevolucao lido,
        Result<DevolucaoPreparada> preparada, CancellationToken cancellationToken)
    {
        PessoaDaBanca pessoa = autoria.Autora();
        await travas.TomarAsync(command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, pessoa, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset instante = autoria.Agora();
        Result<DevolucaoLiberada> liberada = await conferencia.ConferirAsync(
            command, await RelidoAsync(lido, cancellationToken).ConfigureAwait(false), preparada, instante, cancellationToken)
            .ConfigureAwait(false);
        return liberada.IsFailure
            ? Result<CadastroDevolvidoDto>.ValidationFailure(liberada.Errors)
            : await gravacao.GravarAsync(liberada.Value!, pessoa, instante, cancellationToken).ConfigureAwait(false);
    }

    private async Task<CadastroRelidoParaADevolucao> RelidoAsync(CadastroLidoParaADevolucao lido, CancellationToken cancellationToken)
    {
        int agora = await envios.ContarAsync(lido.Envios.InscricaoId, cancellationToken).ConfigureAwait(false);
        return new(lido.Encaminhamento, lido.Documentos with { EnvioDepoisDaLeitura = agora != lido.Envios.Quantos });
    }
}
