namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que os testes dos construtores de cenário têm em comum: o processo com recurso e o que a conferência recusa.</summary>
internal static class ProcessoComRecursoDeTeste
{
    internal static ProcessoSeletivo Criar()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar(
            fase: ProcessoConformeFactory.FaseConforme(ModeloDeFase.RecursoAncoradoEm(ProcessoConformeFactory.ProdutoPreliminarId)));
        ContagemDePrazosDeTeste.DeclararConvencao(processo);

        return processo;
    }

    internal static string[] Codigos(ProcessoSeletivo processo, ConfiguracaoDeclarada configuracao, CadastrosDaConfiguracao cadastros) =>
        [.. ConfiguracaoAptaACongelar.Conferir(processo.Id, configuracao, cadastros).Errors.Select(static causa => causa.Error.Code)];

    internal static string[] Acrescentados(string[] semDefeito, string[] comDefeito) => [.. comDefeito.Except(semDefeito)];
}
