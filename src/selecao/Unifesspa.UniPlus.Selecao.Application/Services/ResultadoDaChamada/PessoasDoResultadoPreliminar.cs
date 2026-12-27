namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// As pessoas de um resultado preliminar da chamada, na ordem do número de inscrição. Cada pessoa da página é registrada antes de qualquer
/// dado sensível ser lido; sem o registro, nada se entrega. Quem não pode ver dado sensível não faz nenhum parecer ser decifrado.
/// Nenhuma leitura se repete por pessoa.
/// </summary>
public sealed class PessoasDoResultadoPreliminar(
    LocalizacaoDaChamada localizacao, IInscricoesPorNumeroReader leitor, IAcessoNaFaseDoProcesso acessos, ParticipacaoDosConvocados situacoes,
    TimeProvider relogio)
{
    public async Task<Result<PaginaDePessoasDoResultadoDto>> ListarAsync(
        ListarPessoasDoResultadoPreliminarQuery pedido, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pedido);
        Result<ChamadaLocalizada> chamada = await localizacao
            .LocalizarAsync(pedido.ProcessoSeletivoId, pedido.FaseId, pedido.ChamadaId, pedido.ProdutoId, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);
        if (chamada.IsFailure)
        {
            return Falha(chamada.Error!);
        }

        PaginaDeInscricoesPorNumero pagina = await leitor
            .PaginarAsync(pedido.ProcessoSeletivoId, chamada.Value!.InscricoesConvocadas, pedido.Ponto, cancellationToken).ConfigureAwait(false);

        return await RegistrarEEntregarAsync(chamada.Value, pagina, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<PaginaDePessoasDoResultadoDto>> RegistrarEEntregarAsync(
        ChamadaLocalizada chamada, PaginaDeInscricoesPorNumero pagina, CancellationToken cancellationToken)
    {
        Guid[] inscricoes = [.. pagina.Itens.Select(static inscricao => inscricao.Id)];
        DecisoesDaProjecao decisoes = await acessos.DecidirClassesAsync(
            new PortaDasPessoasDoResultadoPreliminar(), ProtecaoDeclaradaNoDto.Pares<PessoaDoResultadoPreliminarDto>(),
            chamada.Origem.ProcessoId, chamada.Origem.Fase.FaseId, cancellationToken).ConfigureAwait(false);
        AcessoNaFase acesso = await RegistrarAsync(chamada, inscricoes, cancellationToken).ConfigureAwait(false);
        if (acesso.Resultado != ResultadoDoAcesso.Permitido)
        {
            return Falha(AcessoAoProcesso.RecusaOuNaoEncontrado(acesso.Resultado, ResultadoDaChamadaErrors.NaoEncontrado()));
        }

        Result<IReadOnlyDictionary<Guid, SituacaoDoConvocado>> lidas =
            await situacoes.ApurarAsync(chamada, inscricoes, cancellationToken).ConfigureAwait(false);

        return lidas.IsFailure ? Falha(lidas.Error!) : Result<PaginaDePessoasDoResultadoDto>.Success(Montar(pagina, decisoes, lidas.Value!));
    }

    // A inscrição é dado pessoal, e só permissão com base legal a alcança: das desta lista, só a de dado sensível a declara. Sem
    // ela não se lê nem se entrega pessoa alguma.
    private Task<AcessoNaFase> RegistrarAsync(ChamadaLocalizada chamada, Guid[] inscricoes, CancellationToken cancellationToken) =>
        acessos.RegistrarInscricoesExibidasAsync(
            PermissaoSelecao.DadosSensiveisConsultar.Requisito, chamada.Origem.ProcessoId, chamada.Origem.Fase.FaseId, inscricoes,
            cancellationToken);

    private static PaginaDePessoasDoResultadoDto Montar(
        PaginaDeInscricoesPorNumero pagina, DecisoesDaProjecao decisoes, IReadOnlyDictionary<Guid, SituacaoDoConvocado> situacoes)
    {
        bool mostraNumero = decisoes.PermitePropriedade<PessoaDoResultadoPreliminarDto>(nameof(PessoaDoResultadoPreliminarDto.NumeroInscricao));

        return new([.. pagina.Itens.Select(inscricao => Pessoa(mostraNumero ? inscricao.Numero : null, situacoes[inscricao.Id]))],
            pagina.Anterior, pagina.Proximo);
    }

    private static PessoaDoResultadoPreliminarDto Pessoa(string? numero, SituacaoDoConvocado situacao) => new(
        numero, CodigoComRotulo<ParticipacaoNoResultadoPreliminar>.De(situacao.Participacao), situacao.Analises);

    private static Result<PaginaDePessoasDoResultadoDto> Falha(DomainError erro) => Result<PaginaDePessoasDoResultadoDto>.Failure(erro);
}
