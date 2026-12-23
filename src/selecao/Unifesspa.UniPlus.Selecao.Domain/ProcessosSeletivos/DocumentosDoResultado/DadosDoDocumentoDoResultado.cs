namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O cálculo registrado e o que ele não guarda, para montar os anexos do resultado.</summary>
/// <param name="Vagas">As vagas da versão publicada que o cálculo usou: os cursos e as modalidades, na ordem dela.</param>
/// <param name="Inscricoes">Ao menos as inscrições que o cálculo traz.</param>
public sealed record DadosDoDocumentoDoResultado(
    CalculoDaClassificacao Calculo,
    VagasDeclaradas Vagas,
    FormaDoNomePublico FormaDoNome,
    IReadOnlyCollection<InscricaoNoDocumento> Inscricoes);
