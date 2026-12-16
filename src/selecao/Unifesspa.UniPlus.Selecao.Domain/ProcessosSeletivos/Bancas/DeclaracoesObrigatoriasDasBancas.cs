namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As bancas da configuração que ainda não declaram as modalidades atendidas.</summary>
internal static class DeclaracoesObrigatoriasDasBancas
{
    internal static IEnumerable<FieldError> Conferir(ConfiguracaoDeclarada configuracao, DeclaracoesAusentesEmFasesProtegidas? ausentes = null) =>
        Decisoes(configuracao, ausentes).Where(static decisao => decisao.Obrigatoria)
            .Select(static decisao => ModalidadesDaBanca.Obrigatoria(decisao.Campo));

    internal static IEnumerable<FieldError> Conferir(IReadOnlyList<Decisao> decisoes) =>
        decisoes.Where(static decisao => decisao.Obrigatoria).Select(static decisao => ModalidadesDaBanca.Obrigatoria(decisao.Campo));

    internal static IEnumerable<ItemConformidade> ItensMantidos(IReadOnlyList<Decisao> decisoes) =>
        decisoes.Where(static decisao => decisao.Mantida)
            .Select(static decisao => new ItemConformidade(decisao.Codigo, decisao.Dimensao, decisao.Mensagem, true));

    internal static IReadOnlyList<Decisao> Decisoes(ConfiguracaoDeclarada configuracao, DeclaracoesAusentesEmFasesProtegidas? ausentes) =>
    [
        .. configuracao.Cronograma.CronogramaFases.SelectMany((fase, indice) => fase.BancasRequeridas.Select((banca, posicao) =>
            Criar(configuracao.Cronograma.ConferenciasDasBancas.Buscar(banca.Chave)?.Modalidades,
                ausentes?.ModalidadesDaBancaDaFase(fase.Chave, banca.Chave) == true,
                $"fases[{indice}].{FaseDeclarada.ListaDasBancasRequeridas}[{posicao}]",
                $"fase_banca_modalidades_mantidas_ausentes:{fase.Chave.Valor}:{banca.Chave.Valor}", DimensaoConformidade.Cronograma,
                $"Fase '{fase.Chave.Valor}', banca '{banca.Chave.Valor}': modalidades da convocação mantidas ausentes"))),
        .. configuracao.Avaliacao.Etapas.SelectMany((etapa, indice) => etapa.Bancas.Select((banca, posicao) =>
            Criar(configuracao.Avaliacao.ConferenciasDasBancas.Buscar(banca.Chave)?.Modalidades,
                ausentes?.ModalidadesDaBancaDaEtapa(etapa.Chave, banca.Chave) == true,
                $"etapas[{indice}].{EtapaDeclarada.ListaDasBancas}[{posicao}]",
                $"etapa_banca_modalidades_mantidas_ausentes:{etapa.Chave.Valor}:{banca.Chave.Valor}", DimensaoConformidade.Etapas,
                $"Etapa '{etapa.Nome}', banca '{banca.Chave.Valor}': modalidades da convocação mantidas ausentes"))),
    ];

    private static Decisao Criar(IReadOnlyList<ModalidadeDaConvocacaoCopiada>? modalidades, bool protegida,
        string campo, string codigo, string dimensao, string mensagem) =>
        new(modalidades is not { Count: > 0 } && !(modalidades is null && protegida), modalidades is null && protegida,
            campo, codigo, dimensao, mensagem);

    internal sealed record Decisao(bool Obrigatoria, bool Mantida, string Campo, string Codigo, string Dimensao, string Mensagem);
}
