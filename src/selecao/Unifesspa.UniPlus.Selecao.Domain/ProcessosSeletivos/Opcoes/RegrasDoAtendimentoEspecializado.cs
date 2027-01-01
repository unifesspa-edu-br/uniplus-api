namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cascata;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Classificacao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Desempate;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Prazos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class RegrasDoAtendimentoEspecializado
{
    // Condição e recurso são citados por código, não por Guid: só recusa se o novo conjunto de
    // condições e recursos ofertados deixar de conter um código hoje referenciado por condição viva.
    internal static DomainError? Recusa(ConfiguracaoDeclarada configuracao, AtendimentoEspecializado atendimento)
    {
        HashSet<string> novosCodigos = [.. atendimento.Condicoes.Select(c => c.CondicaoCodigo)];
        if (ReferenciasVivas.ReferenciaDinamicaSeriaInvalidada(configuracao, AtendimentoEspecializado.DadoCondicaoAtendimento, novosCodigos))
        {
            return new DomainError(
                "ProcessoSeletivo.CondicaoAtendimentoReferenciadaPorExigenciaViva",
                "Uma condição cita um código de condição de atendimento que deixaria de ser ofertado. Procure a condição nos documentos exigidos, nos itens, grupos ou páginas do formulário, nas regras de derivação, nos critérios de desempate, nos termos exigidos, nas conferências das bancas, nas condições do público das etapas ou na homologação das inscrições e ajuste-a ou remova-a antes de redefinir o atendimento especializado.");
        }

        HashSet<string> novosRecursos = [.. atendimento.Recursos.Select(static r => r.RecursoCodigo)];
        return ReferenciasVivas.ReferenciaDinamicaSeriaInvalidada(configuracao, AtendimentoEspecializado.DadoRecursoAcessibilidade, novosRecursos)
            ? new DomainError(
                ProcessoSeletivoErrorCodes.RecursoAcessibilidadeReferenciadoPorCondicaoViva,
                "Existe condição referenciando um código de recurso de acessibilidade que deixaria de ser ofertado — ajuste ou remova a condição antes de redefinir o atendimento especializado.")
            : null;
    }
}
