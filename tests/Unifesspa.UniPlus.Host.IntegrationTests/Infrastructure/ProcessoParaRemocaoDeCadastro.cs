namespace Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ProcessoParaRemocaoDeCadastro
{
    internal static AtendimentoEspecializado AtendimentoComDeficiencia(Guid id, string codigo, string nome) =>
        AtendimentoEspecializado.Criar(
            [CondicaoOfertada.Criar(Guid.NewGuid(), "PCD", "Pessoa com deficiência")], [],
            [DeficienciaAtendida.Criar(id, codigo, nome)]).Value!;

    internal static ProcessoSeletivo Criar(string identificador) =>
        ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu,
            OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
}
