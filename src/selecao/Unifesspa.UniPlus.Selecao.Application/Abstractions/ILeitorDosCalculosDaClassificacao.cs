namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Lê os cálculos da classificação registrados para um item do edital, de todos os ciclos, só com as quantidades. Não autoriza: quem chama
/// já decidiu a permissão antes de qualquer leitura (ADR-0078).
/// </summary>
public interface ILeitorDosCalculosDaClassificacao
{
    /// <summary>Uma página, do ciclo e do número maiores para os menores.</summary>
    /// <param name="itemDoEdital">A identidade do item entre versões, e não o identificador dele numa versão.</param>
    Task<PaginaDeCalculosRegistrados> ListarAsync(Guid processoSeletivoId, string itemDoEdital, PedidoDaPaginaEmMemoria pagina, CancellationToken cancellationToken);

    Task<int> ContarAsync(Guid processoSeletivoId, string itemDoEdital, CancellationToken cancellationToken);

    /// <returns>Só a própria linha do cálculo, ou nulo quando ele não existe ou é de outro item.</returns>
    Task<CalculoDaClassificacao?> ObterSemQuantidadesAsync(Guid processoSeletivoId, string itemDoEdital, Guid calculoId, CancellationToken cancellationToken);

    /// <returns>A versão da configuração usada pelo cálculo, ou nulo quando ele não existe ou é de outro item.</returns>
    Task<Guid?> ObterVersaoDaConfiguracaoAsync(Guid processoSeletivoId, string itemDoEdital, Guid calculoId, CancellationToken cancellationToken);

    /// <returns>O cálculo com as quantidades, ou nulo quando ele não existe ou é de outro item.</returns>
    Task<QuantidadesDoCalculo?> ObterAsync(Guid processoSeletivoId, string itemDoEdital, Guid calculoId, CancellationToken cancellationToken);
}

/// <summary>Os cálculos vêm só com a própria linha, sem as ofertas nem as inscrições.</summary>
public sealed record PaginaDeCalculosRegistrados(
    IReadOnlyList<CalculoDaClassificacao> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo);

/// <param name="Calculo">Só a própria linha, sem as ofertas nem as inscrições.</param>
public sealed record QuantidadesDoCalculo(CalculoDaClassificacao Calculo, TotaisDoCalculoDto Totais, IReadOnlyList<QuantidadesDaOferta> Ofertas);

/// <param name="PessoasNaListaDeEspera">Cada pessoa contada uma vez; zero também no cálculo interrompido, que não tem lista.</param>
public sealed record QuantidadesDaOferta(Guid OfertaCursoOrigemId, SituacaoDaOfertaNoCalculo Situacao, int PessoasNaListaDeEspera, int EmpatesSemCriterio,
    IReadOnlyList<QuantidadesDaModalidade> Modalidades);

/// <param name="Vagas">Só a própria linha.</param>
public sealed record QuantidadesDaModalidade(
    VagasDaOfertaNoCalculo Vagas, int OcupadasPorOutraModalidade, int PessoasEmVagaDeOutraModalidade, int PessoasNaListaDeEspera);
