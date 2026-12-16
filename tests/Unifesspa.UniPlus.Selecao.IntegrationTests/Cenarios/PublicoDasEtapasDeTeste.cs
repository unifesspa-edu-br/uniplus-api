namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Cenarios;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class PublicoDasEtapasDeTeste
{
    internal static void DeclararPublicoEBancas(ProcessoSeletivo processo, EtapaProcesso etapa, bool substituir = false)
    {
        Declarar(processo, etapa);
        DeclararBancas(processo, substituir);
    }

    internal static void Declarar(ProcessoSeletivo processo, EtapaProcesso etapa, string dado = "MODALIDADE")
    {
        ModalidadeSelecionada[] modalidades = Modalidades(processo);
        etapa.DefinirCondicaoDoPublico(PredicadoDnf.CriarDeCondicoesAgrupadas(
            [.. modalidades.Select((modalidade, indice) => (indice,
                CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(modalidade.Codigo)).Value!))]).Value!);
    }

    internal static void DeclararBancas(ProcessoSeletivo processo, bool substituir = false)
    {
        ModalidadeSelecionada[] modalidades = Modalidades(processo);
        foreach (IdentidadeDaBanca banca in processo.IdentidadesDasBancas.Where(banca => substituir || !banca.FiltroDeModalidadesDeclarado))
        {
            banca.ConciliarDeclaracao(new(banca.Chave,
                [.. modalidades.Select(static modalidade => ModalidadeDaConvocacaoCopiada.Criar(modalidade.Codigo, modalidade.ModalidadeOrigemId))],
                [.. banca.ItensDeConferencia]));
        }
    }

    private static ModalidadeSelecionada[] Modalidades(ProcessoSeletivo processo) =>
        [.. processo.DistribuicaoVagas.SelectMany(static distribuicao => distribuicao.Modalidades).DistinctBy(static modalidade => modalidade.Codigo)];
}
