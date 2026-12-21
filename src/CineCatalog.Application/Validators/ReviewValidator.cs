using CineCatalog_API.Domain.ValueObjects;
using FluentValidation;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Validators
{
    public class ReviewCreateRequestValidator : AbstractValidator<ReviewCreateRequest>
    {
        public ReviewCreateRequestValidator()
        {
            RuleFor(x => x.Rating)
                .InclusiveBetween(1, ReviewScore.MaxValue).WithMessage(ReviewScore.InvalidMessage);

            RuleFor(x => x.Comment).Custom((comment, context) =>
            {
                if (Review.CommentError(comment) is { } error) context.AddFailure(error);
            });
        }
    }

    public class ReviewUpdateRequestValidator : AbstractValidator<ReviewUpdateRequest>
    {
        public ReviewUpdateRequestValidator()
        {
            RuleFor(x => x.Rating)
                .InclusiveBetween(1, ReviewScore.MaxValue).WithMessage(ReviewScore.InvalidMessage);

            RuleFor(x => x.Comment).Custom((comment, context) =>
            {
                if (Review.CommentError(comment) is { } error) context.AddFailure(error);
            });
        }
    }
}
