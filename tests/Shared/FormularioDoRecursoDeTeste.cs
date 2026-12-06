namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

internal static class FormularioDoRecursoDeTeste
{
    internal static void Definir(ProcessoSeletivo processo, Guid faseId)
    {
        FormularioDeclarado declarado = new FormularioDeclarado(CodigoDoFormulario.Criar("RECURSO_RESULTADO").Value!, faseId, false);
        Result resultado = processo.DefinirFormulario(declarado, "Recurso", FormularioDeTeste.Paginas(PapelDoFormularioDeTeste.IsencaoTaxa), itensDaCriacao: null, consequenciaDaFaltaDeEnvio: null, prazoDeEnvio: null, catalogo: Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio);
        if (resultado.IsFailure)
        {
            throw new InvalidOperationException(resultado.Error?.Message);
        }
    }
}
