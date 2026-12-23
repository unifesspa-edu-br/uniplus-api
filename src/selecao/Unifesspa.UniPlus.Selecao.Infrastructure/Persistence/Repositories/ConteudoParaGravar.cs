namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>As respostas que se gravam para uma inscrição, dadas nela ou numa convocação dela.</summary>
/// <param name="InscricaoId">A inscrição a que as linhas pertencem.</param>
/// <param name="Formulario">As respostas, com a definição de cada uma e o formulário que as pergunta.</param>
/// <param name="MunicipioComNome">Se o município leva o nome conferido, como no que foi enviado; o rascunho só guarda o código.</param>
internal sealed record ConteudoParaGravar(Guid InscricaoId, FormularioDaInscricao Formulario, bool MunicipioComNome)
{
    public static ConteudoParaGravar Da(Inscricao inscricao) =>
        new(inscricao.Id, inscricao.Formulario, MunicipioComNome: !inscricao.EhRascunho);

    public static ConteudoParaGravar Da(PreenchimentoDaConvocacao preenchimento) =>
        new(preenchimento.InscricaoId, preenchimento.Conteudo, MunicipioComNome: preenchimento.EnviadoEm is not null);
}
